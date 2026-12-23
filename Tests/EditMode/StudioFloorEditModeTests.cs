using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameStudioKit.Editor.Installation;
using GameStudioKit.Editor.Live;
using GameStudioKit.Editor.Windows;
using NUnit.Framework;

namespace GameStudioKit.Tests.EditMode
{
    public sealed class StudioFloorEditModeTests
    {
        private const long Start = 1766500000000;

        private static DateTime At(double seconds) =>
            DateTimeOffset.FromUnixTimeMilliseconds(Start + (long)(seconds * 1000)).UtcDateTime;

        private static string Line(double seconds, string name, string agentId = "", string agent = "", string extra = "", string session = "s1") =>
            $"{{\"t\":{Start + (long)(seconds * 1000)},\"e\":\"{name}\",\"s\":\"{session}\",\"a\":\"{agentId}\",\"n\":\"{agent}\"{extra}}}";

        private static StudioFloor Floor(params string[] lines)
        {
            StudioFloor floor = new StudioFloor();

            foreach (string line in lines)
            {
                Assert.IsTrue(LiveEvent.TryParse(line, out LiveEvent liveEvent), line);
                floor.Apply(liveEvent);
            }

            return floor;
        }

        [Test]
        public void Roster_MatchesTheShippedAgents()
        {
            string[] files = Directory.GetFiles(Path.Combine(StudioPackage.Find().SourceRoot, "agents"), "*.md")
                .Select(Path.GetFileNameWithoutExtension).Where(name => !name.StartsWith(StudioLayout.InternalFilePrefix)).ToArray();

            CollectionAssert.AreEquivalent(files, StudioRoster.Departments.SelectMany(room => room.Desks).Select(desk => desk.Agent));
        }

        [Test]
        public void Delegation_GivesTheSubagentItsAssignment()
        {
            StudioFloor floor = Floor(
                Line(0, "UserPromptSubmit", agent: "producer"),
                Line(1, "PreToolUse", agent: "producer", extra: ",\"tool\":\"Agent\",\"d\":\"Implement timer\",\"to\":\"gameplay-programmer\",\"ids\":[\"CORE-03\"]"),
                Line(1.2, "SubagentStart", "a1", "gameplay-programmer"),
                Line(3, "PreToolUse", "a1", "gameplay-programmer", ",\"tool\":\"Edit\",\"d\":\"Assets/Timer.cs\""));

            LiveAgent agent = floor.At("gameplay-programmer", At(4)).Single();

            Assert.AreEqual(LiveAgentState.Working, agent.State);
            Assert.AreEqual("Editing Assets/Timer.cs", agent.Activity);
            Assert.AreEqual("producer", agent.DelegatedBy);
            Assert.AreEqual("Implement timer", agent.Assignment);
            CollectionAssert.AreEqual(new[] { "CORE-03" }, agent.Ids);
        }

        [Test]
        public void Delegation_LoggedAfterTheStart_IsStillAssigned()
        {
            StudioFloor floor = Floor(
                Line(1.2, "SubagentStart", "a1", "qa-tester"),
                Line(1, "PreToolUse", agent: "producer", extra: ",\"tool\":\"Agent\",\"d\":\"Smoke test\",\"to\":\"qa-tester\""));

            Assert.AreEqual("Smoke test", floor.At("qa-tester", At(2)).Single().Assignment);
        }

        [Test]
        public void Permission_WaitsUntilTheSameToolFinishes()
        {
            string request = Line(1, "PermissionRequest", "a1", "2d-artist", ",\"tool\":\"Bash\",\"d\":\"Generate icon\"");
            string late = Line(1.1, "PreToolUse", "a1", "2d-artist", ",\"tool\":\"Bash\",\"d\":\"Generate icon\"");
            string other = Line(5, "PostToolUse", "a1", "2d-artist", ",\"tool\":\"Read\"");
            string done = Line(6, "PostToolUse", "a1", "2d-artist", ",\"tool\":\"Bash\"");

            StudioFloor floor = Floor(request, late, other);
            LiveAgent waiting = floor.Waiting(At(5)).Single();
            Assert.AreEqual("2d-artist", waiting.Name);
            Assert.AreEqual("Needs your permission: Running: Generate icon", waiting.Activity);

            Assert.IsEmpty(Floor(request, late, other, done).Waiting(At(6)));
        }

        [Test]
        public void Permission_Refused_ClearsWithTheNextTool()
        {
            StudioFloor floor = Floor(
                Line(1, "PermissionRequest", agent: "producer", extra: ",\"tool\":\"Bash\""),
                Line(9, "PreToolUse", agent: "producer", extra: ",\"tool\":\"Read\",\"d\":\"a.md\""));

            Assert.IsEmpty(floor.Waiting(At(9)));
        }

        [Test]
        public void Question_WaitsForTheHeadOfStudio()
        {
            string ask = Line(1, "PreToolUse", agent: "producer", extra: ",\"tool\":\"AskUserQuestion\"");
            string prompt = Line(1.1, "PermissionRequest", agent: "producer", extra: ",\"tool\":\"AskUserQuestion\"");
            string answer = Line(60, "PostToolUse", agent: "producer", extra: ",\"tool\":\"AskUserQuestion\"");

            StudioFloor floor = Floor(ask, prompt);
            Assert.AreEqual(1, floor.Waiting(At(30)).Count);
            Assert.AreEqual(1, floor.Feed.Count);
            Assert.IsEmpty(Floor(ask, prompt, answer).Waiting(At(60)));
        }

        [Test]
        public void HandBack_IgnoresLateToolEvents_AndResumes()
        {
            string start = Line(0, "SubagentStart", "a1", "writer");
            string stop = Line(5, "SubagentStop", "a1", "writer");
            string late = Line(4.9, "PreToolUse", "a1", "writer", ",\"tool\":\"Read\"");

            LiveAgent finished = Floor(start, stop, late).At("writer", At(6)).Single();
            Assert.AreEqual(LiveAgentState.Idle, finished.State);
            Assert.AreEqual("Handed back", finished.Activity);

            LiveAgent resumed = Floor(start, stop, late, Line(9, "SubagentStart", "a1", "writer")).At("writer", At(9)).Single();
            Assert.AreEqual(LiveAgentState.Working, resumed.State);
        }

        [Test]
        public void InternalHelperStop_AddsNobody() =>
            Assert.IsEmpty(Floor(Line(0, "SubagentStop", "x9", "producer")).Agents);

        [Test]
        public void SessionEnd_EmptiesTheStudio_EvenWithLateEvents()
        {
            StudioFloor floor = Floor(
                Line(0, "SessionStart", agent: "producer"),
                Line(1, "SubagentStart", "a1", "qa-lead"),
                Line(2, "SessionEnd", agent: "producer"),
                Line(1.9, "PostToolUse", "a1", "qa-lead", ",\"tool\":\"Read\""));

            Assert.IsEmpty(floor.Agents);
        }

        [Test]
        public void Interrupt_StopsEveryone_AndBackgroundWorkWakesUp()
        {
            string[] lines =
            {
                Line(0, "UserPromptSubmit", agent: "producer"),
                Line(1, "SubagentStart", "a1", "composer"),
                Line(2, "Interrupt", agent: "producer")
            };

            Assert.IsTrue(Floor(lines).Agents.All(agent => agent.State == LiveAgentState.Idle));

            StudioFloor floor = Floor(lines.Append(Line(3, "PreToolUse", "a1", "composer", ",\"tool\":\"Read\"")).ToArray());
            Assert.AreEqual(LiveAgentState.Working, floor.At("composer", At(3)).Single().State);
        }

        [Test]
        public void SilentSession_AgesToIdle_ThenLeaves()
        {
            StudioFloor floor = Floor(Line(0, "UserPromptSubmit", agent: "producer"));
            LiveAgent agent = floor.At("producer", At(1)).Single();

            Assert.AreEqual(LiveAgentState.Working, floor.StateOf(agent, At(60)));
            Assert.AreEqual(LiveAgentState.Idle, floor.StateOf(agent, At(31 * 60)));
            Assert.IsEmpty(floor.At("producer", At(9 * 3600)));
        }

        [Test]
        public void Guests_AreAgentsWithoutADesk()
        {
            StudioFloor floor = Floor(
                Line(0, "UserPromptSubmit"),
                Line(1, "SubagentStart", "a1", "Explore"),
                Line(1, "SubagentStart", "a2", "writer"));

            CollectionAssert.AreEquivalent(new[] { StudioFloor.MainSessionName, "Explore" }, floor.Guests(At(2)));
        }

        [TestCase("")]
        [TestCase("not json")]
        [TestCase("[]")]
        [TestCase("{\"t\":\"x\",\"e\":\"Stop\",\"s\":\"1\"}")]
        [TestCase("{\"t\":1,\"e\":\"Stop\"}")]
        [TestCase("{\"t\":9223372036854775807,\"e\":\"Stop\",\"s\":\"1\"}")]
        public void UnusableLines_AreSkipped(string line) => Assert.IsFalse(LiveEvent.TryParse(line, out _));

        [Test]
        public void Log_ReadsNewLines_PartialLines_AndRotation()
        {
            string root = Path.Combine(Path.GetTempPath(), "GameStudioKit-" + Guid.NewGuid().ToString("N"));
            string folder = StudioPaths.ToAbsolute(root, LiveEventLog.FolderPath);
            string path = Path.Combine(folder, LiveEventLog.FileName);
            Directory.CreateDirectory(folder);

            try
            {
                LiveEventLog log = new LiveEventLog(root);
                Assert.IsEmpty(log.ReadNew());

                string partial = Line(1, "Stop");
                File.WriteAllText(path, Line(0, "SessionStart", agent: "yapımcı") + "\n" + partial.Substring(0, 10));
                List<LiveEvent> first = log.ReadNew();
                Assert.AreEqual("yapımcı", first.Single().AgentType);

                File.AppendAllText(path, partial.Substring(10) + "\n");
                Assert.AreEqual("Stop", log.ReadNew().Single().Name);

                File.AppendAllText(path, Line(2, "UserPromptSubmit") + "\n");
                File.Move(path, Path.Combine(folder, LiveEventLog.PreviousFileName));
                File.WriteAllText(path, Line(3, "SessionEnd") + "\n");
                CollectionAssert.AreEqual(new[] { "UserPromptSubmit", "SessionEnd" }, log.ReadNew().Select(entry => entry.Name));
                Assert.IsEmpty(log.ReadNew());
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }
}
