using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace GameStudioKit.Editor.Installation
{
    /// <summary>
    /// Records every managed file the installer wrote and the hash it had when written, so an update can tell
    /// files the user modified from files that are safe to replace. Stored in <c>sha256sum</c> format
    /// (<c>&lt;hash&gt;  &lt;path&gt;</c>) with a <c>#</c> header line.
    /// </summary>
    public sealed class InstallManifest
    {
        #region Constants
        /// <summary>Manifest location relative to the repository root.</summary>
        public const string RelativePath = ".claude/gamestudiokit/install-manifest.txt";
        private const string HeaderPrefix = "# GameStudioKit ";
        private const string Separator = "  ";
        private const string DefaultAgentPrefix = "# default-agent: ";
        #endregion

        #region ReadonlyFields
        private readonly Dictionary<string, string> _entries = new Dictionary<string, string>(StringComparer.Ordinal);
        #endregion

        #region Getters
        /// <summary>Recorded target paths and hashes.</summary>
        public IReadOnlyDictionary<string, string> Entries => _entries;
        /// <summary>True when GameStudioKit set <c>"agent"</c> in <c>.claude/settings.json</c> and may remove it again.</summary>
        public bool DefaultAgentSet { get; set; }
        #endregion

        #region Executes
        /// <summary>Reads the manifest under <paramref name="repositoryRoot"/>; empty when there is none.</summary>
        public static InstallManifest Load(string repositoryRoot)
        {
            InstallManifest manifest = new InstallManifest();
            string path = Path.Combine(repositoryRoot, RelativePath);

            if (!File.Exists(path))
                return manifest;

            foreach (string line in File.ReadAllLines(path))
            {
                if (line.StartsWith(DefaultAgentPrefix, StringComparison.Ordinal))
                {
                    manifest.DefaultAgentSet = true;
                    continue;
                }

                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                    continue;

                int separator = line.IndexOf(Separator, StringComparison.Ordinal);

                if (separator <= 0)
                    continue;

                manifest._entries[line.Substring(separator + Separator.Length)] = line.Substring(0, separator);
            }

            return manifest;
        }

        /// <summary>Writes the manifest under <paramref name="repositoryRoot"/>, sorted by path.</summary>
        public void Save(string repositoryRoot, string packageVersion)
        {
            string path = Path.Combine(repositoryRoot, RelativePath);
            StringBuilder builder = new StringBuilder();

            builder.Append(HeaderPrefix).Append(packageVersion).Append('\n');

            if (DefaultAgentSet)
                builder.Append(DefaultAgentPrefix).Append(SettingsMerge.DefaultAgent).Append('\n');

            foreach (KeyValuePair<string, string> entry in _entries.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                builder.Append(entry.Value).Append(Separator).Append(entry.Key).Append('\n');

            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? repositoryRoot);
            File.WriteAllText(path, builder.ToString(), new UTF8Encoding(false));
        }

        /// <summary>Records <paramref name="hash"/> for <paramref name="targetPath"/>.</summary>
        public void Set(string targetPath, string hash) => _entries[targetPath] = hash;

        /// <summary>Recorded hash of <paramref name="targetPath"/>, or null.</summary>
        public string Get(string targetPath) => _entries.TryGetValue(targetPath, out string hash) ? hash : null;
        #endregion
    }
}
