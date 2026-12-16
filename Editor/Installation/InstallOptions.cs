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
        private readonly bool _registerHooks;
        private readonly bool _defaultAgent;
        #endregion

        #region Getters
        /// <summary>Also install skills into <c>.agents/skills</c> and the block into <c>AGENTS.md</c> for other agent clients.</summary>
        public bool IncludeAgentsMirror => _includeAgentsMirror;
        /// <summary>Replace managed files the user modified or deleted instead of keeping the user's version.</summary>
        public bool OverwriteModified => _overwriteModified;
        /// <summary>Package version written into the install manifest header.</summary>
        public string PackageVersion => _packageVersion;
        /// <summary>Register the studio hooks in <c>.claude/settings.json</c>; when false, GameStudioKit's hooks are removed from it.</summary>
        public bool RegisterHooks => _registerHooks;
        /// <summary>Set <c>"agent": "producer"</c> in <c>.claude/settings.json</c> so every session runs as the producer.</summary>
        public bool DefaultAgent => _defaultAgent;
        #endregion

        #region Constructor
        public InstallOptions(bool includeAgentsMirror, bool overwriteModified, string packageVersion)
            : this(includeAgentsMirror, overwriteModified, packageVersion, true, false)
        {
        }

        public InstallOptions(bool includeAgentsMirror, bool overwriteModified, string packageVersion, bool registerHooks,
            bool defaultAgent)
        {
            _includeAgentsMirror = includeAgentsMirror;
            _overwriteModified = overwriteModified;
            _packageVersion = packageVersion;
            _registerHooks = registerHooks;
            _defaultAgent = defaultAgent;
        }
        #endregion
    }
}
