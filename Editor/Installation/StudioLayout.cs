using System.Collections.Generic;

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
        /// <summary>Files whose name starts with this prefix document the package folders and are never installed.</summary>
        public const string InternalFilePrefix = "_";
        #endregion

        #region ReadonlyFields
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
