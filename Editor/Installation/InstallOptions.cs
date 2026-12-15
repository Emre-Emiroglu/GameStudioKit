namespace GameStudioKit.Editor.Installation
{
    /// <summary>
    /// Choices that change what the installer plans.
    /// </summary>
    public readonly struct InstallOptions
    {
        #region ReadonlyFields
        private readonly bool _includeAgentsMirror;
        private readonly bool _overwriteModified;
        private readonly string _packageVersion;
        #endregion

        #region Getters
        /// <summary>Also install skills into <c>.agents/skills</c> and the block into <c>AGENTS.md</c> for other agent clients.</summary>
        public bool IncludeAgentsMirror => _includeAgentsMirror;
        /// <summary>Replace managed files the user modified or deleted instead of keeping the user's version.</summary>
        public bool OverwriteModified => _overwriteModified;
        /// <summary>Package version written into the install manifest header.</summary>
        public string PackageVersion => _packageVersion;
        #endregion

        #region Constructor
        public InstallOptions(bool includeAgentsMirror, bool overwriteModified, string packageVersion)
        {
            _includeAgentsMirror = includeAgentsMirror;
            _overwriteModified = overwriteModified;
            _packageVersion = packageVersion;
        }
        #endregion
    }
}
