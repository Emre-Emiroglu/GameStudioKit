using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace GameStudioKit.Editor.Installation
{
    /// <summary>
    /// Copies the agent skills that packages ship in their <c>Skills~/&lt;skill&gt;</c> folders (every
    /// <c>com.emreemiroglu.*</c> package does) into the repository's <c>.claude/skills</c> (and
    /// <c>.agents/skills</c>), so the studio's agents can load the stack's package skills.
    /// <para>Synced skills are listed in <see cref="RecordRelativePath"/>. A skill folder that exists but was not
    /// synced earlier belongs to the user and is never replaced.</para>
    /// </summary>
    public static class PackageSkillSync
    {
        #region Constants
        /// <summary>List of synced skill folder names, relative to the repository root.</summary>
        public const string RecordRelativePath = ".claude/gamestudiokit/package-skills.txt";
        private const string SkillsFolderName = "Skills~";
        private const string SkillFileName = "SKILL.md";
        private static readonly string[] TargetFolders = { ".claude/skills", ".agents/skills" };
        #endregion

        #region Executes
        /// <summary>
        /// Syncs the skills of every package root in <paramref name="packageRoots"/>. Returns one line per skill
        /// ("synced X" or "skipped X: reason").
        /// </summary>
        public static List<string> Sync(IEnumerable<string> packageRoots, string repositoryRoot, bool includeAgentsMirror)
        {
            HashSet<string> previous = LoadRecord(repositoryRoot);
            HashSet<string> synced = new HashSet<string>(StringComparer.Ordinal);
            List<string> report = new List<string>();
            IEnumerable<string> targets = includeAgentsMirror ? TargetFolders : TargetFolders.Take(1);

            foreach (string packageRoot in packageRoots.OrderBy(root => root, StringComparer.Ordinal))
            {
                string skills = Path.Combine(packageRoot, SkillsFolderName);

                if (!Directory.Exists(skills))
                    continue;

                foreach (string skill in Directory.GetDirectories(skills).OrderBy(path => path, StringComparer.Ordinal))
                {
                    if (!File.Exists(Path.Combine(skill, SkillFileName)))
                        continue;

                    string name = Path.GetFileName(skill);

                    if (synced.Contains(name))
                    {
                        report.Add($"skipped {name}: another package already ships a skill with this name");
                        continue;
                    }

                    bool userOwned = targets.Any(target =>
                        Directory.Exists(StudioPaths.ToAbsolute(repositoryRoot, StudioLayout.Join(target, name))) &&
                        !previous.Contains(name));

                    if (userOwned)
                    {
                        report.Add($"skipped {name}: a skill folder with this name exists and was not synced by GameStudioKit");
                        continue;
                    }

                    foreach (string target in targets)
                        CopyDirectory(skill, StudioPaths.ToAbsolute(repositoryRoot, StudioLayout.Join(target, name)));

                    synced.Add(name);
                    report.Add($"synced {name}");
                }
            }

            SaveRecord(repositoryRoot, synced.Union(previous.Where(name =>
                Directory.Exists(StudioPaths.ToAbsolute(repositoryRoot, StudioLayout.Join(TargetFolders[0], name))))));

            return report;
        }
        #endregion

        #region Utilities
        private static HashSet<string> LoadRecord(string repositoryRoot)
        {
            string path = Path.Combine(repositoryRoot, RecordRelativePath);

            return File.Exists(path)
                ? new HashSet<string>(File.ReadAllLines(path).Where(line => line.Length > 0), StringComparer.Ordinal)
                : new HashSet<string>(StringComparer.Ordinal);
        }

        private static void SaveRecord(string repositoryRoot, IEnumerable<string> names)
        {
            string path = Path.Combine(repositoryRoot, RecordRelativePath);
            string text = string.Join("\n", names.Distinct().OrderBy(name => name, StringComparer.Ordinal));

            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? repositoryRoot);
            File.WriteAllText(path, text.Length == 0 ? string.Empty : text + "\n", new UTF8Encoding(false));
        }

        private static void CopyDirectory(string source, string target)
        {
            if (Directory.Exists(target))
                Directory.Delete(target, true);

            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta", StringComparison.Ordinal))
                    continue;

                string destination = Path.Combine(target, Path.GetRelativePath(source, file));

                Directory.CreateDirectory(Path.GetDirectoryName(destination) ?? target);
                File.Copy(file, destination, true);
            }
        }
        #endregion
    }
}
