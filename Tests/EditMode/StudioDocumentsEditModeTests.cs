using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameStudioKit.Editor.Documents;
using NUnit.Framework;

namespace GameStudioKit.Tests.EditMode
{
    public sealed class StudioDocumentsEditModeTests
    {
        private const string Backlog = @"# Backlog

> Owner: producer

## Milestone: M1 Core loop — play one level

| ID | Task | Owner | Depends on | Status |
|---|---|---|---|---|
| CORE-01 | Boot scene | gameplay-programmer | — | done |
| CORE-02 | Score panel | ui-programmer | CORE-01 | review |
| CORE-03 | Level timer | gameplay-programmer | CORE-01 | todo |
| CORE-04 | Old idea | gameplay-programmer | — | cut |
| CORE-05 | Pause | `gameplay-programmer` | CORE-02, CORE-03 | **todo** |

### CORE-03 Level timer
- **Owner:** gameplay-programmer · **Size:** S
- **Refs:** GDD §4 · TDD §3 SYS-02
- **Goal:** the level ends when the timer reaches zero.
- **Acceptance criteria:**
  - [ ] timer counts down from the level data
  - [x] `LevelEnded` fires once
- **Status:** todo

## Milestone: M2 Meta — shop

| ID | Task | Owner | Depends on | Status |
|---|---|---|---|---|
| ECO-01 | Coins | economy-designer | CORE-03 | todo |

## Areas

| Prefix | Area |
|---|---|
| CORE | Boot |
";

        private const string Bugs = @"| ID | Title | Severity | Priority | Status | Owner |
|---|---|---|---|---|---|
| BUG-001 | HUD: crash | critical | P1 | new | — |
| BUG-002 | Menu: typo | minor | P2 | triaged | — |
| BUG-003 | Save: lost | major | P0 | verified | — |
| BUG-004 | Shop: price | major | P0 | in-progress | — |
";

        private const string Assets = @"## Summary

| ID | Asset | Kind | Owner | Provider | Status |
|---|---|---|---|---|---|
| ART-001 | Coin | sprite | 2d-artist | ludo | staged |
| ART-002 | Gem | sprite | 2d-artist | local | placeholder |

## ART-001 Coin
- **Provenance:** (one line per generation)
  - 2026-12-15 — ludo image create, 2 credits
## ART-002 Gem
- **Provenance:** (one line per generation)
  - <date> — template line
";

        [Test]
        public void Backlog_Reads_Milestones_Tasks_And_Sections()
        {
            BacklogDocument backlog = BacklogDocument.Parse(Backlog);

            Assert.AreEqual(2, backlog.Milestones.Count);
            Assert.AreEqual("M1 Core loop", backlog.Milestones[0].Name);
            Assert.AreEqual("play one level", backlog.Milestones[0].Goal);
            Assert.AreEqual(5, backlog.Milestones[0].Tasks.Count);
            Assert.AreEqual(4, backlog.Milestones[0].Total);
            Assert.AreEqual(1, backlog.Milestones[0].Done);

            BacklogTask timer = backlog.Tasks.Single(task => task.Id == "CORE-03");
            Assert.AreEqual("the level ends when the timer reaches zero.", timer.Goal);
            Assert.AreEqual("GDD §4 · TDD §3 SYS-02", timer.Refs);
            Assert.AreEqual("gameplay-programmer", MarkdownText.Field(MarkdownText.Lines("- **Owner:** gameplay-programmer · **Size:** S"), "Owner"));
            CollectionAssert.AreEqual(new[] { "[ ] timer counts down from the level data", "[x] LevelEnded fires once" },
                timer.AcceptanceCriteria);
            Assert.AreEqual("CORE", timer.Area);
            StringAssert.StartsWith("### CORE-03", MarkdownText.Lines(Backlog)[timer.Line - 1]);

            BacklogTask pause = backlog.Tasks.Single(task => task.Id == "CORE-05");
            Assert.AreEqual("gameplay-programmer", pause.Owner);
            Assert.AreEqual("todo", pause.Status);
            CollectionAssert.AreEqual(new[] { "CORE-02", "CORE-03" }, pause.DependsOn);
        }

        [Test]
        public void Backlog_Current_Milestone_And_Ready_Tasks()
        {
            BacklogDocument backlog = BacklogDocument.Parse(Backlog);

            Assert.AreEqual("M1 Core loop", backlog.CurrentMilestone.Name);
            CollectionAssert.AreEqual(new[] { "CORE-03" }, backlog.ReadyTasks().Select(task => task.Id));
            Assert.AreEqual(0, BacklogDocument.Parse(string.Empty).Milestones.Count);
            Assert.IsNull(BacklogDocument.Parse(null).CurrentMilestone);
        }

        [Test]
        public void Bugs_And_Asset_Lists_Are_Read()
        {
            BugDocument bugs = BugDocument.Parse(Bugs);
            CollectionAssert.AreEqual(new[] { "BUG-001", "BUG-002", "BUG-004" }, bugs.Open.Select(bug => bug.Id));
            CollectionAssert.AreEqual(new[] { "BUG-001", "BUG-004" }, bugs.Urgent.Select(bug => bug.Id));

            AssetListDocument assets = AssetListDocument.Parse(Assets);
            Assert.AreEqual(2, assets.Assets.Count);
            Assert.AreEqual(1, assets.Count("staged"));
            Assert.IsTrue(assets.HasProvenance("ART-001"));
            Assert.IsFalse(assets.HasProvenance("ART-002"));
        }

        [Test]
        public void Front_Matter_Reads_Nested_Keys_And_Strips_Comments()
        {
            Dictionary<string, string> values = MarkdownText.FrontMatter(
                "---\n# comment\nstudio_name: \"Nova\"   # name\ntesting: manual\napprovals:\n  commits: ask\ngeneration:\n  budget_per_session:\n    ludo: 0\nplatforms: [android, ios]\n---\nbody: no\n");

            Assert.AreEqual("Nova", values["studio_name"]);
            Assert.AreEqual("ask", values["approvals.commits"]);
            Assert.AreEqual("0", values["generation.budget_per_session.ludo"]);
            Assert.AreEqual("[android, ios]", values["platforms"]);
            Assert.IsFalse(values.ContainsKey("body"));
        }

        [Test]
        public void Snapshot_Reads_Repository_And_Staging()
        {
            string root = Path.Combine(Path.GetTempPath(), "GameStudioKitTests", Path.GetRandomFileName());

            try
            {
                Write(root, "Studio/head-of-studio.md", "---\nstudio_name: Nova\nhead_of_studio: Emre\ntesting: manual\n---\n");
                Write(root, "Studio/Production/active.md", "# Active\n- **Phase:** Development\n- **Current focus:** —\n- **Next step:** /dev-task CORE-03\n");
                Write(root, "Studio/Production/backlog.md", Backlog);
                Write(root, "Studio/Production/gates/gdd.md", "approved");
                Write(root, "Studio/Art/asset-list.md", Assets);
                Directory.CreateDirectory(Path.Combine(root, "Game", "Assets", "_Studio", "Staging", "ART-001"));
                Directory.CreateDirectory(Path.Combine(root, "Game", "Assets", "_Studio", "Staging", "ART-002"));

                StudioSnapshot snapshot = StudioSnapshot.Load(root, "Game");

                Assert.IsTrue(snapshot.HasProfile);
                Assert.IsFalse(snapshot.NeedsSetup);
                Assert.AreEqual("Nova", snapshot.Profile("studio_name"));
                Assert.AreEqual("Development", snapshot.Phase);
                Assert.AreEqual(string.Empty, snapshot.Focus);
                Assert.AreEqual("/dev-task CORE-03", snapshot.NextStep);
                CollectionAssert.AreEqual(new[] { "gdd" }, snapshot.Gates);
                CollectionAssert.AreEqual(new[] { "ART-002" }, snapshot.StagedWithoutProvenance);
                Assert.IsTrue(snapshot.Exists(BacklogDocument.RelativePath));
                Assert.IsTrue(StudioSnapshot.Load(Path.Combine(root, "Game")).NeedsSetup);
            }
            finally
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
        }

        [Test]
        public void Task_Mapping_Follows_Status_And_Priority_Rules()
        {
            BacklogDocument backlog = BacklogDocument.Parse(Backlog);
            Dictionary<string, SyncedTask> existing = new Dictionary<string, SyncedTask>
            {
                ["CORE-04"] = new SyncedTask("CORE-04 Old idea", "", TaskSyncStatus.ToDo, TaskSyncPriority.Low, "", "", ""),
                ["OLD-09"] = new SyncedTask("OLD-09 Removed", "", TaskSyncStatus.ToDo, TaskSyncPriority.Low, "", "", ""),
                ["My own note"] = new SyncedTask("My own note", "", TaskSyncStatus.ToDo, TaskSyncPriority.Low, "", "", "")
            };

            List<TaskSyncAction> actions = BacklogTaskMapping.Plan(backlog, existing);
            Dictionary<string, TaskSyncAction> byName = actions.ToDictionary(action => action.Name);

            Assert.AreEqual(TaskSyncKind.Create, byName["CORE-01"].Kind);
            Assert.AreEqual(TaskSyncStatus.Done, byName["CORE-01"].Task.Status);
            Assert.AreEqual(TaskSyncPriority.Low, byName["CORE-01"].Task.Priority);
            Assert.AreEqual(TaskSyncStatus.InProgress, byName["CORE-02"].Task.Status);
            Assert.AreEqual(TaskSyncPriority.High, byName["CORE-02"].Task.Priority);
            Assert.AreEqual(TaskSyncPriority.Normal, byName["CORE-03"].Task.Priority);
            Assert.AreEqual(TaskSyncPriority.Low, byName["ECO-01"].Task.Priority);
            Assert.AreEqual("CORE-03 Level timer", byName["CORE-03"].Task.Title);
            Assert.AreEqual("M1 Core loop", byName["CORE-03"].Task.Category);
            Assert.AreEqual("gameplay-programmer", byName["CORE-03"].Task.Assignee);
            StringAssert.Contains("Goal: the level ends", byName["CORE-03"].Task.Description);
            StringAssert.EndsWith(BacklogTaskMapping.Footer, byName["CORE-03"].Task.Description);
            Assert.AreEqual(TaskSyncKind.Delete, byName["CORE-04"].Kind);
            Assert.AreEqual(TaskSyncKind.Delete, byName["OLD-09"].Kind);
            Assert.AreEqual(TaskSyncKind.Keep, byName["My own note"].Kind);

            Dictionary<string, SyncedTask> synced = actions
                .Where(action => action.Kind == TaskSyncKind.Create || action.Kind == TaskSyncKind.Keep)
                .ToDictionary(action => action.Name, action => action.Task);
            Assert.IsTrue(BacklogTaskMapping.Plan(backlog, synced)
                .All(action => action.Kind == TaskSyncKind.Unchanged || action.Kind == TaskSyncKind.Keep));

            synced["CORE-03"] = new SyncedTask("edited in the window", "", TaskSyncStatus.Done, TaskSyncPriority.High, "", "", "");
            Assert.AreEqual(TaskSyncKind.Update, BacklogTaskMapping.Plan(backlog, synced).Single(action => action.Name == "CORE-03").Kind);
        }

        private static void Write(string root, string relative, string content)
        {
            string path = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? root);
            File.WriteAllText(path, content);
        }
    }
}
