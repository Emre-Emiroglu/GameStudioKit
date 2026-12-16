namespace GameStudioKit.Editor.Installation
{
    /// <summary>
    /// How a file shipped in <c>Studio~</c> is installed.
    /// </summary>
    public enum InstallCategory
    {
        /// <summary>Owned by the package: tracked in the install manifest, updated while the user has not modified it.</summary>
        Managed,
        /// <summary>Starting file for the user: written once when missing, never updated or tracked.</summary>
        Seed,
        /// <summary>A marked block inside a user file (CLAUDE.md, AGENTS.md): only the text between the markers is replaced.</summary>
        Block,
        /// <summary>GameStudioKit's hook registrations (and optional default agent) merged into <c>.claude/settings.json</c>.</summary>
        Settings
    }
}
