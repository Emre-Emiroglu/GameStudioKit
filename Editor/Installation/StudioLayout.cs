using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace GameStudioKit.Editor.Installation
{
    /// <summary>
    /// Where each part of <c>Studio~</c> goes in the repository. Paths use '/' separators; targets are
    /// relative to the repository root.
    /// </summary>
    public static class StudioLayout
    {
        #region Constants
        /// <summary>Folder inside the package that holds everything the installer copies.</summary>
        public const string SourceFolderName = "Studio~";
        /// <summary>
        /// The same folder in the <c>.unitypackage</c> build, which installs the package under <c>Assets/</c>: Unity
        /// does not import folders ending with '~', so there it is named without one.
        /// </summary>
        public const string AssetsSourceFolderName = "StudioSource";
        /// <summary>Package manifest file name.</summary>
        public const string PackageManifestName = "package.json";
        /// <summary>Files whose name starts with this prefix document the package folders and are never installed.</summary>
        public const string InternalFilePrefix = "_";
        #endregion

        #region ReadonlyFields
        private static readonly Regex VersionPattern =
            new Regex("\"version\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.Compiled);

        private static readonly LayoutRule[] Rules =
        {
            new LayoutRule("agents", ".claude/agents", InstallCategory.Managed, false),
            new LayoutRule("skills", ".claude/skills", InstallCategory.Managed, false),
            new LayoutRule("skills", ".agents/skills", InstallCategory.Managed, true),
            new LayoutRule("rules", ".claude/rules", InstallCategory.Managed, false),
            new LayoutRule("hooks", ".claude/hooks", InstallCategory.Managed, false),
            new LayoutRule("library", ".claude/gamestudiokit", InstallCategory.Managed, false),
            new LayoutRule("seed", "", InstallCategory.Seed, false),
            new LayoutRule("blocks/CLAUDE.md", "CLAUDE.md", InstallCategory.Block, false),
            new LayoutRule("blocks/AGENTS.md", "AGENTS.md", InstallCategory.Block, true)
        };
        #endregion

        #region Getters
        /// <summary>All rules in install order.</summary>
        public static IReadOnlyList<LayoutRule> All => Rules;
        #endregion

        #region Executes
        /// <summary>
        /// The studio source folder of a package root: <see cref="SourceFolderName"/> (Package Manager install) or
        /// <see cref="AssetsSourceFolderName"/> (<c>.unitypackage</c> install); null when neither exists.
        /// </summary>
        public static string FindSourceRoot(string packageRoot)
        {
            if (string.IsNullOrEmpty(packageRoot))
                return null;

            foreach (string name in new[] { SourceFolderName, AssetsSourceFolderName })
            {
                string folder = Path.Combine(packageRoot, name);

                if (Directory.Exists(folder))
                    return folder;
            }

            return null;
        }

        /// <summary>The <c>version</c> of the package root's <c>package.json</c>; null when it cannot be read.</summary>
        public static string ReadPackageVersion(string packageRoot)
        {
            string path = string.IsNullOrEmpty(packageRoot) ? null : Path.Combine(packageRoot, PackageManifestName);

            if (path == null || !File.Exists(path))
                return null;

            Match match = VersionPattern.Match(File.ReadAllText(path));

            return match.Success ? match.Groups[1].Value : null;
        }

        /// <summary>Joins relative path parts with '/' and drops empty parts.</summary>
        public static string Join(string left, string right)
        {
            if (string.IsNullOrEmpty(left))
                return right;

            return string.IsNullOrEmpty(right) ? left : left.TrimEnd('/') + "/" + right.TrimStart('/');
        }
        #endregion
    }

    /// <summary>
    /// Maps one source folder (or file, for blocks) of <c>Studio~</c> to a target in the repository.
    /// </summary>
    public readonly struct LayoutRule
    {
        #region ReadonlyFields
        private readonly string _source;
        private readonly string _target;
        private readonly InstallCategory _category;
        private readonly bool _agentsMirror;
        #endregion

        #region Getters
        /// <summary>Path relative to <c>Studio~</c>.</summary>
        public string Source => _source;
        /// <summary>Path relative to the repository root; empty means the root itself.</summary>
        public string Target => _target;
        /// <summary>How the files are installed.</summary>
        public InstallCategory Category => _category;
        /// <summary>True when the rule only applies with <see cref="InstallOptions.IncludeAgentsMirror"/>.</summary>
        public bool AgentsMirror => _agentsMirror;
        #endregion

        #region Constructor
        public LayoutRule(string source, string target, InstallCategory category, bool agentsMirror)
        {
            _source = source;
            _target = target;
            _category = category;
            _agentsMirror = agentsMirror;
        }
        #endregion
    }
}
