namespace GameStudioKit.Editor.Installation
{
    /// <summary>
    /// One planned operation on one target file.
    /// </summary>
    public readonly struct InstallAction
    {
        #region ReadonlyFields
        private readonly InstallActionKind _kind;
        private readonly InstallCategory _category;
        private readonly string _sourcePath;
        private readonly string _targetPath;
        private readonly string _reason;
        private readonly string _content;
        #endregion

        #region Getters
        /// <summary>What happens to the file.</summary>
        public InstallActionKind Kind => _kind;
        /// <summary>How the file is installed.</summary>
        public InstallCategory Category => _category;
        /// <summary>Absolute path of the shipped file; empty for deletions.</summary>
        public string SourcePath => _sourcePath;
        /// <summary>Target path relative to the repository root, with '/' separators.</summary>
        public string TargetPath => _targetPath;
        /// <summary>Human readable explanation, mostly for skipped files.</summary>
        public string Reason => _reason;
        /// <summary>Full text to write for <see cref="InstallCategory.Block"/> and <see cref="InstallCategory.Settings"/> actions; otherwise null.</summary>
        public string Content => _content;
        /// <summary>True when applying the action writes or deletes a file.</summary>
        public bool ChangesDisk => _kind is InstallActionKind.Create or InstallActionKind.Update or
            InstallActionKind.Overwrite or InstallActionKind.Delete;
        #endregion

        #region Constructor
        public InstallAction(InstallActionKind kind, InstallCategory category, string sourcePath, string targetPath,
            string reason = "", string content = null)
        {
            _kind = kind;
            _category = category;
            _sourcePath = sourcePath;
            _targetPath = targetPath;
            _reason = reason;
            _content = content;
        }
        #endregion

        #region Core
        public override string ToString() =>
            string.IsNullOrEmpty(_reason) ? $"{_kind} {_targetPath}" : $"{_kind} {_targetPath} ({_reason})";
        #endregion
    }
}
