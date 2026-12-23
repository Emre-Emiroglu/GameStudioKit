using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameStudioKit.Editor.Installation;

namespace GameStudioKit.Editor.Documents
{
    /// <summary>
    /// Everything the dashboard shows, read once from the <c>Studio/</c> documents of a repository: the Head of
    /// Studio profile, <c>active.md</c>, the backlog, bugs, asset lists, gate records, the key documents and the
    /// staging folder. Read-only; missing files are simply absent.
    /// </summary>
    public sealed class StudioSnapshot
    {
        #region Constants
        /// <summary>Head of Studio profile relative to the repository root.</summary>
        public const string ProfilePath = "Studio/head-of-studio.md";
        /// <summary>Session state relative to the repository root.</summary>
        public const string ActivePath = "Studio/Production/active.md";
        /// <summary>Gate records folder relative to the repository root.</summary>
        public const string GatesPath = "Studio/Production/gates";
        /// <summary>Staging folder relative to a Unity project.</summary>
        public const string StagingPath = "Assets/_Studio/Staging";
        private const string DecisionHeading = "Head of Studio decision";
        #endregion

        #region StaticReadonlyFields
        /// <summary>Key documents of the pipeline in phase order: label and path relative to the repository root.</summary>
        public static readonly (string label, string path)[] KeyDocuments =
        {
            ("Concept", "Studio/Design/concept.md"),
            ("GDD", "Studio/Design/gdd.md"),
            ("TDD", "Studio/Technical/tdd.md"),
            ("Backlog", BacklogDocument.RelativePath),
            ("Art bible", "Studio/Art/art-bible.md"),
            ("Audio bible", "Studio/Audio/audio-bible.md"),
            ("Test plan", "Studio/QA/test-plan.md"),
            ("KPIs", "Studio/Publishing/kpis.md")
        };
        #endregion

        #region ReadonlyFields
        private readonly string _repositoryRoot;
        private readonly Dictionary<string, string> _profile;
        private readonly bool _hasProfile;
        private readonly string _activeText;
        private readonly BacklogDocument _backlog;
        private readonly BugDocument _bugs;
        private readonly AssetListDocument _artAssets;
        private readonly AssetListDocument _audioAssets;
        private readonly List<string> _gates;
        private readonly List<string> _approvedGates;
        private readonly List<string> _stagedWithoutProvenance;
        #endregion

        #region Getters
        /// <summary>Repository root the snapshot was read from.</summary>
        public string RepositoryRoot => _repositoryRoot;
        /// <summary>True when <c>Studio/head-of-studio.md</c> exists.</summary>
        public bool HasProfile => _hasProfile;
        /// <summary>True when the profile is still the template (no studio name and no Head of Studio name).</summary>
        public bool NeedsSetup => !_hasProfile || (Profile("studio_name").Length == 0 && Profile("head_of_studio").Length == 0);
        /// <summary>Full text of <c>active.md</c>; empty without it.</summary>
        public string ActiveText => _activeText;
        /// <summary>Phase field of <c>active.md</c>.</summary>
        public string Phase => ActiveField("Phase");
        /// <summary>Current focus field of <c>active.md</c>.</summary>
        public string Focus => ActiveField("Current focus");
        /// <summary>Open decisions field of <c>active.md</c>.</summary>
        public string OpenDecisions => ActiveField("Open decisions for the Head of Studio");
        /// <summary>Next step field of <c>active.md</c>.</summary>
        public string NextStep => ActiveField("Next step");
        /// <summary>The backlog (empty when there is none).</summary>
        public BacklogDocument Backlog => _backlog;
        /// <summary>The bug database (empty when there is none).</summary>
        public BugDocument Bugs => _bugs;
        /// <summary>The art asset list (empty when there is none).</summary>
        public AssetListDocument ArtAssets => _artAssets;
        /// <summary>The audio asset list (empty when there is none).</summary>
        public AssetListDocument AudioAssets => _audioAssets;
        /// <summary>Gate record file names (without extension), sorted.</summary>
        public IReadOnlyList<string> Gates => _gates;
        /// <summary>Gate records whose decision by the Head of Studio is an approval.</summary>
        public IReadOnlyList<string> ApprovedGates => _approvedGates;
        /// <summary>Asset IDs that have a staging folder but no provenance line (or no asset-list entry).</summary>
        public IReadOnlyList<string> StagedWithoutProvenance => _stagedWithoutProvenance;
        #endregion

        #region Constructor
        private StudioSnapshot(string repositoryRoot, IEnumerable<string> unityProjectRoots)
        {
            _repositoryRoot = repositoryRoot;
            string profileText = Read(ProfilePath);
            _hasProfile = profileText != null;
            _profile = MarkdownText.FrontMatter(profileText);
            _activeText = Read(ActivePath) ?? string.Empty;
            _backlog = BacklogDocument.Parse(Read(BacklogDocument.RelativePath));
            _bugs = BugDocument.Parse(Read(BugDocument.RelativePath));
            _artAssets = AssetListDocument.Parse(Read(AssetListDocument.ArtPath));
            _audioAssets = AssetListDocument.Parse(Read(AssetListDocument.AudioPath));
            _gates = ListGates();
            _approvedGates = _gates.Where(gate => IsApprovedGate(Read($"{GatesPath}/{gate}.md"))).ToList();
            _stagedWithoutProvenance = FindStagedWithoutProvenance(unityProjectRoots);
        }
        #endregion

        #region Executes
        /// <summary>
        /// Reads the studio of <paramref name="repositoryRoot"/>. <paramref name="unityProjectRoots"/> are the
        /// Unity project folders whose staging folder is checked (absolute, or relative to the repository).
        /// </summary>
        public static StudioSnapshot Load(string repositoryRoot, params string[] unityProjectRoots) =>
            new StudioSnapshot(Path.GetFullPath(repositoryRoot), unityProjectRoots ?? Array.Empty<string>());

        /// <summary>A profile value by dotted key (<c>approvals.commits</c>); empty when missing.</summary>
        public string Profile(string key) => _profile.TryGetValue(key, out string value) ? value : string.Empty;

        /// <summary>
        /// True when the first line under <c>## Head of Studio decision</c> of a gate record starts with
        /// "Approved" (with or without accepted concerns).
        /// </summary>
        public static bool IsApprovedGate(string text)
        {
            string decision = MarkdownText.Lines(text ?? string.Empty)
                .SkipWhile(line => !(line.StartsWith("#", StringComparison.Ordinal) && line.IndexOf(DecisionHeading, StringComparison.OrdinalIgnoreCase) >= 0))
                .Skip(1).FirstOrDefault(line => !string.IsNullOrWhiteSpace(line));

            return decision != null && decision.TrimStart(' ', '-', '*', '_').StartsWith("Approved", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Absolute path of a repository-relative path.</summary>
        public string FullPath(string relativePath) => StudioPaths.ToAbsolute(_repositoryRoot, relativePath);

        /// <summary>True when the repository-relative file exists.</summary>
        public bool Exists(string relativePath) => File.Exists(FullPath(relativePath));
        #endregion

        #region Utilities
        private string Read(string relativePath)
        {
            string path = FullPath(relativePath);

            return File.Exists(path) ? File.ReadAllText(path) : null;
        }

        private string ActiveField(string name)
        {
            string value = MarkdownText.Field(MarkdownText.Lines(_activeText), name);

            return value == "—" || value == "-" ? string.Empty : value;
        }

        private List<string> ListGates()
        {
            string folder = FullPath(GatesPath);

            return Directory.Exists(folder)
                ? Directory.GetFiles(folder, "*.md").Select(Path.GetFileNameWithoutExtension)
                    .OrderBy(name => name, StringComparer.Ordinal).ToList()
                : new List<string>();
        }

        private List<string> FindStagedWithoutProvenance(IEnumerable<string> unityProjectRoots)
        {
            List<string> missing = new List<string>();

            foreach (string root in unityProjectRoots.Where(root => !string.IsNullOrEmpty(root)).Distinct())
            {
                string staging = Path.Combine(Path.IsPathRooted(root) ? root : FullPath(root), StagingPath);

                if (!Directory.Exists(staging))
                    continue;

                foreach (string id in Directory.GetDirectories(staging).Select(Path.GetFileName).OrderBy(id => id, StringComparer.Ordinal))
                {
                    if (!_artAssets.HasProvenance(id) && !_audioAssets.HasProvenance(id) && !missing.Contains(id))
                        missing.Add(id);
                }
            }

            return missing;
        }
        #endregion
    }
}
