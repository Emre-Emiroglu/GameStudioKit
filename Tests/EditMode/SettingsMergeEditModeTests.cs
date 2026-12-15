using System;
using System.Collections.Generic;
using System.IO;
using GameStudioKit.Editor.Installation;
using NUnit.Framework;

namespace GameStudioKit.Tests.EditMode
{
    public sealed class SettingsMergeEditModeTests
    {
        private const string Command = "python3 .claude/hooks/gamestudiokit/studio_hooks.py pre-write";
        private const string OldCommand = "python3 .claude/hooks/gamestudiokit/studio_hooks.py old-subcommand";
        private const string Spec =
            "{\"hooks\": {\"PreToolUse\": [{\"matcher\": \"Write|Edit\", \"hooks\": [{\"type\": \"command\", \"command\": \"" +
            Command + "\", \"timeout\": 10}]}]}}";
        private const string UserSettings =
            "{\n  \"permissions\": {\"allow\": [\"Bash(git status)\"]},\n  \"model\": \"opus\",\n" +
            "  \"hooks\": {\"PreToolUse\": [{\"matcher\": \"Bash\", \"hooks\": [{\"type\": \"command\", \"command\": \"./mine.sh\"}]}]},\n" +
            "  \"cleanupPeriodDays\": 1.50\n}";

        [Test]
        public void Json_Round_Trip_Keeps_Key_Order_And_Number_Text()
        {
            string text = SimpleJson.Serialize(SimpleJson.Parse("{\"b\": 1.50, \"a\": [], \"c\": {}, \"d\": \"\\u00e7\\n\", \"e\": [true, null]}"));

            Assert.AreEqual("{\n  \"b\": 1.50,\n  \"a\": [],\n  \"c\": {},\n  \"d\": \"ç\\n\",\n  \"e\": [\n    true,\n    null\n  ]\n}\n", text);
        }

        [Test]
        public void Invalid_Json_Throws_Format_Exception()
        {
            Assert.Throws<FormatException>(() => SimpleJson.Parse("{\"a\": 1,}"));
            Assert.Throws<FormatException>(() => SettingsMerge.Merge("[1]", Spec, true, false, false));
        }

        [Test]
        public void Merge_Into_Missing_File_Adds_Hooks()
        {
            SettingsMergeResult result = SettingsMerge.Merge(null, Spec, true, false, false);

            Assert.IsTrue(result.Changed);
            StringAssert.Contains(Command, result.Content);
            Assert.IsFalse(result.Content.Contains("\"agent\""));
        }

        [Test]
        public void Merge_Without_Hooks_Or_Agent_Creates_No_File()
        {
            Assert.IsFalse(SettingsMerge.Merge(null, Spec, false, false, false).Changed);
        }

        [Test]
        public void Merge_Keeps_User_Settings_And_Hooks()
        {
            SettingsMergeResult result = SettingsMerge.Merge(UserSettings, Spec, true, false, false);
            JsonObject settings = (JsonObject)SimpleJson.Parse(result.Content);
            List<object> preToolUse = PreToolUse(settings);

            Assert.AreEqual("permissions", settings.Entries[0].Key);
            Assert.AreEqual("model", settings.Entries[1].Key);
            StringAssert.Contains("\"cleanupPeriodDays\": 1.50", result.Content);
            Assert.AreEqual(2, preToolUse.Count);
            StringAssert.Contains("./mine.sh", SimpleJson.Serialize(preToolUse[0]));
            StringAssert.Contains(Command, SimpleJson.Serialize(preToolUse[1]));
        }

        [Test]
        public void Merge_Twice_Is_Unchanged_And_Replaces_Old_Own_Hooks()
        {
            string withOld = SettingsMerge.Merge(UserSettings, Spec.Replace(Command, OldCommand), true, false, false).Content;
            SettingsMergeResult updated = SettingsMerge.Merge(withOld, Spec, true, false, false);
            SettingsMergeResult again = SettingsMerge.Merge(updated.Content, Spec, true, false, false);

            Assert.IsTrue(updated.Changed);
            Assert.IsFalse(updated.Content.Contains(OldCommand));
            Assert.AreEqual(2, PreToolUse((JsonObject)SimpleJson.Parse(updated.Content)).Count);
            Assert.IsFalse(again.Changed);
        }

        [Test]
        public void Hooks_Off_Removes_Only_Own_Hooks()
        {
            string installed = SettingsMerge.Merge(UserSettings, Spec, true, false, false).Content;
            SettingsMergeResult removed = SettingsMerge.Merge(installed, Spec, false, false, false);

            Assert.IsFalse(removed.Content.Contains(Command));
            StringAssert.Contains("./mine.sh", removed.Content);
            Assert.AreEqual(SimpleJson.Serialize(SimpleJson.Parse(UserSettings)), removed.Content);

            string onlyOurs = SettingsMerge.Merge(null, Spec, true, false, false).Content;
            Assert.AreEqual("{}\n", SettingsMerge.Merge(onlyOurs, Spec, false, false, false).Content);
        }

        [Test]
        public void Default_Agent_Is_Added_Kept_And_Removed_Only_When_Ours()
        {
            SettingsMergeResult added = SettingsMerge.Merge(UserSettings, Spec, true, true, false);
            Assert.IsTrue(added.AgentSet);
            StringAssert.Contains("\"agent\": \"producer\"", added.Content);

            SettingsMergeResult removed = SettingsMerge.Merge(added.Content, Spec, true, false, true);
            Assert.IsFalse(removed.AgentSet);
            Assert.IsFalse(removed.Content.Contains("\"agent\""));

            string userAgent = UserSettings.Replace("\"model\"", "\"agent\": \"producer\",\n  \"model\"");
            Assert.IsTrue(SettingsMerge.Merge(userAgent, Spec, true, false, false).Content.Contains("\"agent\": \"producer\""));

            string otherAgent = UserSettings.Replace("\"model\"", "\"agent\": \"reviewer\",\n  \"model\"");
            SettingsMergeResult kept = SettingsMerge.Merge(otherAgent, Spec, true, true, false);
            Assert.IsFalse(kept.AgentSet);
            StringAssert.Contains("\"agent\": \"reviewer\"", kept.Content);
            StringAssert.Contains("reviewer", kept.Note);
        }

        [Test]
        public void Installer_Registers_Hooks_Records_Agent_And_Skips_Invalid_Settings()
        {
            string root = Path.Combine(Path.GetTempPath(), "GameStudioKitTests", Path.GetRandomFileName());
            string source = Path.Combine(root, "Studio~");
            string repository = Path.Combine(root, "Repo");

            try
            {
                Directory.CreateDirectory(Path.Combine(source, "settings"));
                Directory.CreateDirectory(Path.Combine(repository, ".claude"));
                File.WriteAllText(Path.Combine(source, "settings", "hooks.json"), Spec);
                string settingsPath = Path.Combine(repository, ".claude", "settings.json");

                Run(source, repository, true);
                StringAssert.Contains(Command, File.ReadAllText(settingsPath));
                StringAssert.Contains("\"agent\": \"producer\"", File.ReadAllText(settingsPath));
                Assert.IsTrue(InstallManifest.Load(repository).DefaultAgentSet);

                Run(source, repository, false);
                Assert.IsFalse(File.ReadAllText(settingsPath).Contains("\"agent\""));
                Assert.IsFalse(InstallManifest.Load(repository).DefaultAgentSet);

                File.WriteAllText(settingsPath, "{ not json");
                InstallPlan plan = Run(source, repository, false);
                Assert.AreEqual(1, plan.Count(InstallActionKind.Skip));
                Assert.AreEqual("{ not json", File.ReadAllText(settingsPath));
            }
            finally
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
        }

        private static InstallPlan Run(string source, string repository, bool defaultAgent)
        {
            StudioInstaller installer = new StudioInstaller(source, repository,
                new InstallOptions(false, false, "0.0.0-test", true, defaultAgent));
            InstallPlan plan = installer.CreatePlan();
            installer.Apply(plan);

            return plan;
        }

        private static List<object> PreToolUse(JsonObject settings)
        {
            settings.TryGet("hooks", out object hooks);
            ((JsonObject)hooks).TryGet("PreToolUse", out object groups);

            return (List<object>)groups;
        }
    }
}
