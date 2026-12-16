using System.IO;
using System.Linq;
using GameStudioKit.Editor.Installation;
using NUnit.Framework;

namespace GameStudioKit.Tests.EditMode
{
    public sealed class StudioInstallerEditModeTests
    {
        private const string Version = "0.0.0-test";
        private string _root;
        private string _source;
        private string _repository;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "GameStudioKitTests", Path.GetRandomFileName());
            _source = Path.Combine(_root, "Studio~");
            _repository = Path.Combine(_root, "Repo");

            Directory.CreateDirectory(_repository);
            Directory.CreateDirectory(Path.Combine(_repository, ".git"));

            WriteSource("agents/producer.md", "producer v1");
            WriteSource("agents/_index.md", "package docs, never installed");
            WriteSource("skills/gdd/SKILL.md", "gdd v1");
            WriteSource("library/templates/gdd.md", "template v1");
            WriteSource("seed/Studio/head-of-studio.md", "profile seed");
            WriteSource("blocks/CLAUDE.md", "studio block v1");
            WriteSource("blocks/AGENTS.md", "agents block v1");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }

        [Test]
        public void First_Install_Creates_Files_And_Manifest()
        {
            Install(true);

            Assert.AreEqual("producer v1", ReadTarget(".claude/agents/producer.md"));
            Assert.AreEqual("gdd v1", ReadTarget(".claude/skills/gdd/SKILL.md"));
            Assert.AreEqual("gdd v1", ReadTarget(".agents/skills/gdd/SKILL.md"));
            Assert.AreEqual("template v1", ReadTarget(".claude/gamestudiokit/templates/gdd.md"));
            Assert.AreEqual("profile seed", ReadTarget("Studio/head-of-studio.md"));
            StringAssert.Contains("studio block v1", ReadTarget("CLAUDE.md"));
            StringAssert.Contains("agents block v1", ReadTarget("AGENTS.md"));
            Assert.IsFalse(File.Exists(Target(".claude/agents/_index.md")));
            Assert.IsTrue(File.Exists(Target(InstallManifest.RelativePath)));
        }

        [Test]
        public void Without_Mirror_Skips_Agents_Folder_And_Agents_Md()
        {
            Install(false);

            Assert.IsFalse(Directory.Exists(Target(".agents")));
            Assert.IsFalse(File.Exists(Target("AGENTS.md")));
        }

        [Test]
        public void Second_Install_Without_Source_Changes_Changes_Nothing()
        {
            Install(true);

            InstallPlan plan = CreateInstaller(true, false).CreatePlan();

            Assert.IsFalse(plan.HasChanges, string.Join("\n", plan.Actions));
        }

        [Test]
        public void Update_Replaces_Unmodified_File()
        {
            Install(true);
            WriteSource("agents/producer.md", "producer v2");

            Install(true);

            Assert.AreEqual("producer v2", ReadTarget(".claude/agents/producer.md"));
        }

        [Test]
        public void Update_Keeps_File_Modified_By_User()
        {
            Install(true);
            File.WriteAllText(Target(".claude/agents/producer.md"), "my producer");
            WriteSource("agents/producer.md", "producer v2");

            InstallPlan plan = Install(true);

            Assert.AreEqual("my producer", ReadTarget(".claude/agents/producer.md"));
            Assert.IsTrue(plan.Actions.Any(action =>
                action.TargetPath == ".claude/agents/producer.md" && action.Kind == InstallActionKind.Skip));

            Install(true);

            Assert.AreEqual("my producer", ReadTarget(".claude/agents/producer.md"), "still kept on the next update");
        }

        [Test]
        public void Overwrite_Option_Replaces_Modified_File()
        {
            Install(true);
            File.WriteAllText(Target(".claude/agents/producer.md"), "my producer");

            CreateInstaller(true, true).Apply(CreateInstaller(true, true).CreatePlan());

            Assert.AreEqual("producer v1", ReadTarget(".claude/agents/producer.md"));
        }

        [Test]
        public void File_Deleted_By_User_Is_Not_Restored()
        {
            Install(true);
            File.Delete(Target(".claude/agents/producer.md"));

            Install(true);

            Assert.IsFalse(File.Exists(Target(".claude/agents/producer.md")));
        }

        [Test]
        public void Existing_User_File_With_Same_Name_Is_Kept()
        {
            Directory.CreateDirectory(Target(".claude/agents"));
            File.WriteAllText(Target(".claude/agents/producer.md"), "user's own producer");

            Install(true);

            Assert.AreEqual("user's own producer", ReadTarget(".claude/agents/producer.md"));
        }

        [Test]
        public void File_No_Longer_Shipped_Is_Removed_Only_When_Unmodified()
        {
            WriteSource("agents/old.md", "old");
            WriteSource("agents/old-modified.md", "old");
            Install(true);
            File.WriteAllText(Target(".claude/agents/old-modified.md"), "edited");
            File.Delete(Path.Combine(_source, "agents", "old.md"));
            File.Delete(Path.Combine(_source, "agents", "old-modified.md"));

            Install(true);

            Assert.IsFalse(File.Exists(Target(".claude/agents/old.md")));
            Assert.AreEqual("edited", ReadTarget(".claude/agents/old-modified.md"));
        }

        [Test]
        public void Seed_File_Is_Never_Updated()
        {
            Install(true);
            File.WriteAllText(Target("Studio/head-of-studio.md"), "filled profile");
            WriteSource("seed/Studio/head-of-studio.md", "profile seed v2");

            Install(true);

            Assert.AreEqual("filled profile", ReadTarget("Studio/head-of-studio.md"));
        }

        [Test]
        public void Block_Keeps_User_Text_And_Replaces_Only_Block()
        {
            File.WriteAllText(Target("CLAUDE.md"), "# My Project\n\nMy rules.\n");

            Install(true);
            WriteSource("blocks/CLAUDE.md", "studio block v2");
            Install(true);

            string text = ReadTarget("CLAUDE.md");

            StringAssert.StartsWith("# My Project\n\nMy rules.\n", text);
            StringAssert.Contains("studio block v2", text);
            StringAssert.DoesNotContain("studio block v1", text);
            Assert.AreEqual(1, CountOccurrences(text, ManagedBlock.EndMarker));
        }

        [Test]
        public void Repository_Root_Is_Found_Above_Unity_Project()
        {
            string unityProject = Path.Combine(_repository, "my-game");
            Directory.CreateDirectory(unityProject);

            Assert.AreEqual(Path.GetFullPath(_repository), StudioPaths.FindRepositoryRoot(unityProject));
        }

        [Test]
        public void Package_Skill_Sync_Never_Replaces_User_Skill()
        {
            string package = Path.Combine(_root, "com.emreemiroglu.pool");
            Directory.CreateDirectory(Path.Combine(package, "Skills~", "unity-pool"));
            Directory.CreateDirectory(Path.Combine(package, "Skills~", "mine"));
            File.WriteAllText(Path.Combine(package, "Skills~", "unity-pool", "SKILL.md"), "pool skill");
            File.WriteAllText(Path.Combine(package, "Skills~", "mine", "SKILL.md"), "package version");
            Directory.CreateDirectory(Target(".claude/skills/mine"));
            File.WriteAllText(Target(".claude/skills/mine/SKILL.md"), "user version");

            PackageSkillSync.Sync(new[] { package }, _repository, false);
            PackageSkillSync.Sync(new[] { package }, _repository, false);

            Assert.AreEqual("pool skill", ReadTarget(".claude/skills/unity-pool/SKILL.md"));
            Assert.AreEqual("user version", ReadTarget(".claude/skills/mine/SKILL.md"));
        }

        [Test]
        public void Source_Root_Prefers_Studio_Tilde_And_Falls_Back_To_StudioSource()
        {
            string package = Path.Combine(_root, "Package");
            Directory.CreateDirectory(package);
            Assert.IsNull(StudioLayout.FindSourceRoot(package));

            Directory.CreateDirectory(Path.Combine(package, StudioLayout.AssetsSourceFolderName));
            Assert.AreEqual(Path.Combine(package, StudioLayout.AssetsSourceFolderName), StudioLayout.FindSourceRoot(package));

            Directory.CreateDirectory(Path.Combine(package, StudioLayout.SourceFolderName));
            Assert.AreEqual(Path.Combine(package, StudioLayout.SourceFolderName), StudioLayout.FindSourceRoot(package));
        }

        [Test]
        public void Package_Version_Is_Read_From_Package_Json()
        {
            string package = Path.Combine(_root, "Package");
            Directory.CreateDirectory(package);
            Assert.IsNull(StudioLayout.ReadPackageVersion(package));

            File.WriteAllText(Path.Combine(package, "package.json"), "{\n  \"name\": \"x\",\n  \"version\" : \"1.2.3\"\n}");
            Assert.AreEqual("1.2.3", StudioLayout.ReadPackageVersion(package));
        }

        [Test]
        public void Meta_Files_Of_An_Assets_Copy_Are_Not_Installed()
        {
            WriteSource("agents/producer.md.meta", "fileFormatVersion: 2");
            WriteSource("agents.meta", "fileFormatVersion: 2");

            Install(false);

            Assert.IsTrue(File.Exists(Target(".claude/agents/producer.md")));
            Assert.IsFalse(File.Exists(Target(".claude/agents/producer.md.meta")));
            Assert.IsFalse(InstallManifest.Load(_repository).Entries.Keys.Any(path => path.EndsWith(".meta")));
        }

        private InstallPlan Install(bool mirror)
        {
            StudioInstaller installer = CreateInstaller(mirror, false);
            InstallPlan plan = installer.CreatePlan();

            installer.Apply(plan);

            return plan;
        }

        private StudioInstaller CreateInstaller(bool mirror, bool overwrite) =>
            new StudioInstaller(_source, _repository, new InstallOptions(mirror, overwrite, Version));

        private void WriteSource(string relative, string content)
        {
            string path = Path.Combine(_source, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? _source);
            File.WriteAllText(path, content);
        }

        private string Target(string relative) => StudioPaths.ToAbsolute(_repository, relative);

        private string ReadTarget(string relative) => File.ReadAllText(Target(relative));

        private static int CountOccurrences(string text, string value) =>
            (text.Length - text.Replace(value, string.Empty).Length) / value.Length;
    }
}
