using System.IO;

namespace GameStudioKit.Editor.Installation
{
    /// <summary>
    /// Finds the repository root the studio is installed into. Claude Code reads <c>.claude/</c> and
    /// <c>CLAUDE.md</c> from the folder it is started in, which is the repository root, while the Unity project
    /// can live in a sub-folder (CoreGameTemplate keeps it in <c>core-game-template/</c>).
    /// </summary>
    public static class StudioPaths
    {
        #region Constants
        private const string GitFolderName = ".git";
        #endregion

        #region Executes
        /// <summary>
        /// Walks up from <paramref name="unityProjectRoot"/> to the first folder that holds <c>.git</c> (a folder,
        /// or a file in worktrees and submodules). Returns <paramref name="unityProjectRoot"/> when there is none.
        /// </summary>
        public static string FindRepositoryRoot(string unityProjectRoot)
        {
            DirectoryInfo directory = new DirectoryInfo(unityProjectRoot);

            while (directory != null)
            {
                string git = Path.Combine(directory.FullName, GitFolderName);

                if (Directory.Exists(git) || File.Exists(git))
                    return directory.FullName;

                directory = directory.Parent;
            }

            return Path.GetFullPath(unityProjectRoot);
        }

        /// <summary>Path of <paramref name="path"/> relative to <paramref name="root"/>, with '/' separators.</summary>
        public static string GetRelativePath(string root, string path) =>
            Path.GetRelativePath(root, path).Replace('\\', '/');

        /// <summary>Absolute path of a repository-relative path.</summary>
        public static string ToAbsolute(string repositoryRoot, string relativePath) =>
            Path.GetFullPath(Path.Combine(repositoryRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        #endregion
    }
}
