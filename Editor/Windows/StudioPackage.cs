using System.IO;
using GameStudioKit.Editor.Installation;
using UnityEditor.Compilation;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace GameStudioKit.Editor.Windows
{
    /// <summary>
    /// Where the running GameStudioKit lives: a Package Manager package (git URL, embedded or local) or a copy under
    /// <c>Assets/</c> imported from the <c>.unitypackage</c>. Gives the studio source folder and the version either way.
    /// </summary>
    public sealed class StudioPackage
    {
        #region Constants
        private const string AssemblyName = "GameStudioKit.Editor";
        private const string UnknownVersion = "unknown";
        #endregion

        #region ReadonlyFields
        private readonly string _root;
        private readonly string _sourceRoot;
        private readonly string _version;
        private readonly bool _fromPackageManager;
        #endregion

        #region Getters
        /// <summary>Absolute path of the package root (the folder with <c>package.json</c>).</summary>
        public string Root => _root;
        /// <summary>Absolute path of the studio source folder (<c>Studio~</c> or <c>StudioSource</c>).</summary>
        public string SourceRoot => _sourceRoot;
        /// <summary>Package version from the Package Manager or <c>package.json</c>.</summary>
        public string Version => _version;
        /// <summary>True for a Package Manager install, false for a copy under <c>Assets/</c>.</summary>
        public bool FromPackageManager => _fromPackageManager;
        #endregion

        #region Constructor
        private StudioPackage(string root, string sourceRoot, string version, bool fromPackageManager)
        {
            _root = root;
            _sourceRoot = sourceRoot;
            _version = version;
            _fromPackageManager = fromPackageManager;
        }
        #endregion

        #region Executes
        /// <summary>The running package, or null when its studio source folder cannot be found.</summary>
        public static StudioPackage Find()
        {
            PackageInfo info = PackageInfo.FindForAssembly(typeof(StudioPackage).Assembly);

            if (info != null && !string.IsNullOrEmpty(info.resolvedPath))
            {
                string source = StudioLayout.FindSourceRoot(info.resolvedPath);

                return source == null ? null : new StudioPackage(info.resolvedPath, source, info.version, true);
            }

            string asmdef = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(AssemblyName);

            if (string.IsNullOrEmpty(asmdef))
                return null;

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
            string editorFolder = Path.GetDirectoryName(Path.GetFullPath(Path.Combine(projectRoot, asmdef)));
            string root = Path.GetDirectoryName(editorFolder);
            string sourceRoot = StudioLayout.FindSourceRoot(root);

            return sourceRoot == null
                ? null
                : new StudioPackage(root, sourceRoot, StudioLayout.ReadPackageVersion(root) ?? UnknownVersion, false);
        }
        #endregion
    }
}
