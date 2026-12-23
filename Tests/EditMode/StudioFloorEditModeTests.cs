using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameStudioKit.Editor.Documents;
using GameStudioKit.Editor.Installation;
using GameStudioKit.Editor.Live;
using GameStudioKit.Editor.Windows;
using GameStudioKit.Editor.Windows.Floor;
using NUnit.Framework;
using UnityEngine;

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

        [Test]
        public void Handoffs_GoThere_AndBack_AndAreTakenOnce()
        {
            StudioFloor floor = Floor(
                Line(1, "PreToolUse", agent: "producer", extra: ",\"tool\":\"Agent\",\"d\":\"Plan\",\"to\":\"qa-lead\""),
                Line(1.2, "SubagentStart", "a1", "qa-lead"),
                Line(9, "SubagentStop", "a1", "qa-lead"));

            CollectionAssert.AreEqual(new[] { "producer>qa-lead", "qa-lead>producer" },
                floor.TakeHandoffs().Select(handoff => $"{handoff.From}>{handoff.To}"));
            Assert.IsEmpty(floor.TakeHandoffs());
        }

        [TestCase("- **Approved with concerns accepted** — 2026-12-23", true)]
        [TestCase("Approved — 2026-12-23 — go", true)]
        [TestCase("Rejected — 2026-12-23", false)]
        [TestCase("<Approved | Approved with concerns accepted | Rejected> — <date>", false)]
        [TestCase("", false)]
        public void Gate_IsPassedOnlyByTheHeadOfStudio(string decision, bool expected) =>
            Assert.AreEqual(expected, StudioSnapshot.IsApprovedGate("# Gate review: gdd\n## Recommendation\nApproved\n\n## Head of Studio decision\n\n" + decision + "\n"));

        [TestCase(440f)]
        [TestCase(900f)]
        [TestCase(1600f)]
        public void Paths_KeepOutOfOtherRooms(float width)
        {
            FloorLayout layout = new FloorLayout(StudioRoster.Departments, width);
            string[] agents = StudioRoster.Departments.SelectMany(room => room.Desks).Select(desk => desk.Agent).ToArray();

            foreach (string from in agents)
            {
                foreach (string to in agents.Where(agent => agent != from))
                {
                    layout.TryGetSeat(from, out FloorSeat start);
                    layout.TryGetSeat(to, out FloorSeat end);
                    List<Vector2> path = layout.FindPath(from, to);
                    Assert.AreEqual(start.Position, path[0]);
                    Assert.IsTrue(end.Rect.Contains(path[path.Count - 1]), $"{from} > {to}");

                    for (int index = 1; index < path.Count; index++)
                    {
                        Vector2 middle = (path[index - 1] + path[index]) * 0.5f;
                        Assert.IsTrue(Mathf.Approximately(path[index - 1].x, path[index].x) || Mathf.Approximately(path[index - 1].y, path[index].y));
                        Assert.IsTrue(path[index].x >= 0f && path[index].x <= width, $"{from} > {to} leaves the floor");
                        FloorRoom crossed = layout.Rooms.FirstOrDefault(room => room != start.Room && room != end.Room && room.Rect.Contains(middle));
                        Assert.IsNull(crossed, $"{from} > {to} crosses {crossed?.Department.Name}");
                    }
                }
            }
        }

        [Test]
        public void Walk_CarriesThere_ReturnsEmptyHanded()
        {
            Vector2[] path = { Vector2.zero, new Vector2(100f, 0f), new Vector2(100f, 160f) };

            Assert.IsTrue(FloorWalk.Sample(path, 0.1f).IsCarrying);
            Assert.AreEqual(path[2], FloorWalk.Sample(path, 1.2f).Position);
            FloorWalkStep back = FloorWalk.Sample(path, 1.8f);
            Assert.IsFalse(back.IsCarrying);
            Assert.AreEqual(Vector2.down, back.Direction);
            Assert.IsTrue(FloorWalk.Sample(path, 10f).IsDone);
            Assert.AreEqual(path[0], FloorWalk.Sample(path, 10f).Position);
        }

        [Test]
        public void Characters_AreCompleteInEveryPose()
        {
            foreach (CharacterPose pose in Enum.GetValues(typeof(CharacterPose)))
            {
                foreach (CharacterFacing facing in Enum.GetValues(typeof(CharacterFacing)))
                {
                    for (int hair = 0; hair < 4; hair++)
                    {
                        char[][] rows = PixelCharacter.Draw(hair, true, pose, facing);
                        Assert.AreEqual(PixelCharacter.Height, rows.Length);
                        Assert.IsTrue(rows.All(row => row.Length == PixelCharacter.Width && row.All(pixel => "HSETtRPB.".IndexOf(pixel) >= 0)));
                        Assert.AreEqual(facing != CharacterFacing.Back, rows.Any(row => row.Contains('E')));
                    }
                }
            }
        }

        [Test]
        public void Chat_SendsToTheInbox_AndReadsReplies()
        {
            string root = Path.Combine(Path.GetTempPath(), "GameStudioKit-" + Guid.NewGuid().ToString("N"));
            string folder = StudioPaths.ToAbsolute(root, LiveEventLog.FolderPath);

            try
            {
                StudioChat chat = new StudioChat(root);
                Assert.IsFalse(chat.IsEnabled);
                chat.SetEnabled(true);
                Assert.IsTrue(chat.IsEnabled);
                Assert.AreEqual("*\n", File.ReadAllText(Path.Combine(folder, ".gitignore")));

                chat.Send("s1", "qa-lead", "  Çok \"iyi\"\ndevam  ");
                Assert.AreEqual(1, chat.PendingCount("s1"));
                Assert.AreEqual(0, chat.PendingCount("s2"));
                JsonObject sent = (JsonObject)SimpleJson.Parse(File.ReadAllText(Directory.GetFiles(Path.Combine(folder, "inbox", "s1")).Single()));
                Assert.IsTrue(sent.TryGet("text", out object text));
                Assert.AreEqual("Çok \"iyi\"\ndevam", text);

                Assert.IsFalse(chat.IsListening("s1"));
                Assert.IsFalse(chat.Refresh());
                File.WriteAllText(Path.Combine(folder, "chat.jsonl"), $"{{\"t\":{Start},\"s\":\"s1\",\"from\":\"producer\",\"to\":\"\",\"text\":\"Tamam\"}}\nbroken\n");
                Assert.IsTrue(chat.Refresh());
                Assert.IsFalse(chat.Refresh());
                Assert.AreEqual("Tamam", chat.Messages.Single().Text);

                chat.SetEnabled(false);
                Assert.IsFalse(chat.IsEnabled);
                Assert.AreEqual(0, chat.PendingCount("s1"));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Test]
        public void Chat_ClipboardNamesTheDesk()
        {
            Assert.AreEqual("For qa-lead: Test it", ChatPanel.Compose("qa-lead", " Test it "));
            Assert.AreEqual("Hello", ChatPanel.Compose("", "Hello"));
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
