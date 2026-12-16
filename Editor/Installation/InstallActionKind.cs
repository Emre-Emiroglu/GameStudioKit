namespace GameStudioKit.Editor.Installation
{
    /// <summary>
    /// What the installer does with one target file.
    /// </summary>
    public enum InstallActionKind
    {
        /// <summary>The file does not exist yet and is written.</summary>
        Create,
        /// <summary>The file was installed earlier, is unmodified and the package ships a newer version.</summary>
        Update,
        /// <summary>The file was modified by the user and is replaced because overwriting was requested.</summary>
        Overwrite,
        /// <summary>The file is no longer shipped by the package and was not modified, so it is removed.</summary>
        Delete,
        /// <summary>The file is already up to date (or is a seed file that already exists).</summary>
        Unchanged,
        /// <summary>The file is left as it is (modified or deleted by the user, or a same-named file the user owns).</summary>
        Skip
    }
}
