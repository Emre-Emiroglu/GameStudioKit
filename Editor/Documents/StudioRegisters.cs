using System;
using System.Collections.Generic;
using System.Linq;

namespace GameStudioKit.Editor.Documents
{
    /// <summary>
    /// <c>Studio/QA/bugs.md</c>: the summary table (<c>| ID | Title | Severity | Priority | Status | Owner |</c>).
    /// </summary>
    public sealed class BugDocument
    {
        #region Constants
        /// <summary>Location relative to the repository root.</summary>
        public const string RelativePath = "Studio/QA/bugs.md";
        private static readonly string[] OpenStates = { "new", "triaged", "in-progress", "reopened" };
        #endregion

        #region ReadonlyFields
        private readonly List<StudioRecord> _bugs = new List<StudioRecord>();
        #endregion

        #region Getters
        /// <summary>Every bug in the summary table.</summary>
        public IReadOnlyList<StudioRecord> Bugs => _bugs;
        /// <summary>Bugs not yet fixed (new, triaged, in progress, reopened).</summary>
        public IEnumerable<StudioRecord> Open => _bugs.Where(bug => OpenStates.Contains(bug.Status));
        /// <summary>Open bugs that are critical or P0, the ones that stop other work.</summary>
        public IEnumerable<StudioRecord> Urgent => Open.Where(bug => bug.Severity == "critical" || bug.Priority == "p0");
        #endregion

        #region Executes
        /// <summary>Reads the bug database text.</summary>
        public static BugDocument Parse(string text)
        {
            BugDocument document = new BugDocument();
            document._bugs.AddRange(StudioRecord.ReadTables(text, "title"));

            return document;
        }
        #endregion
    }

    /// <summary>
    /// <c>Studio/Art/asset-list.md</c> or <c>Studio/Audio/asset-list.md</c>: the summary table
    /// (<c>| ID | Asset | Kind | Owner | Provider | Status |</c>) and one <c>## ID</c> section per asset with its
    /// provenance lines.
    /// </summary>
    public sealed class AssetListDocument
    {
        #region Constants
        /// <summary>Art asset list relative to the repository root.</summary>
        public const string ArtPath = "Studio/Art/asset-list.md";
        /// <summary>Audio asset list relative to the repository root.</summary>
        public const string AudioPath = "Studio/Audio/asset-list.md";
        private const string ProvenanceField = "**Provenance:**";
        #endregion

        #region ReadonlyFields
        private readonly List<StudioRecord> _assets = new List<StudioRecord>();
        private readonly HashSet<string> _withProvenance = new HashSet<string>(StringComparer.Ordinal);
        #endregion

        #region Getters
        /// <summary>Every asset in the summary table.</summary>
        public IReadOnlyList<StudioRecord> Assets => _assets;
        #endregion

        #region Executes
        /// <summary>Reads an asset list text.</summary>
        public static AssetListDocument Parse(string text)
        {
            AssetListDocument document = new AssetListDocument();
            document._assets.AddRange(StudioRecord.ReadTables(text, "asset"));

            foreach (MarkdownSection section in MarkdownText.IdSections(text, 2).Values)
            {
                if (HasProvenance(section.Lines))
                    document._withProvenance.Add(section.Id);
            }

            return document;
        }

        /// <summary>True when the asset's section has at least one filled-in provenance line.</summary>
        public bool HasProvenance(string id) => _withProvenance.Contains(id);

        /// <summary>Number of assets with <paramref name="status"/> (lower case).</summary>
        public int Count(string status) => _assets.Count(asset => asset.Status == status);
        #endregion

        #region Utilities
        private static bool HasProvenance(IReadOnlyList<string> lines)
        {
            for (int index = 0; index < lines.Count; index++)
            {
                if (lines[index].IndexOf(ProvenanceField, StringComparison.Ordinal) < 0)
                    continue;

                for (int next = index + 1; next < lines.Count; next++)
                {
                    string line = lines[next].Trim();

                    if (!line.StartsWith("- ", StringComparison.Ordinal))
                        break;

                    if (line.IndexOf("<date>", StringComparison.Ordinal) < 0)
                        return true;
                }
            }

            return false;
        }
        #endregion
    }

    /// <summary>
    /// A row of an ID'd register table (bugs, assets): ID, title, status and the optional columns the
    /// templates use. Values are cleaned; status, severity and priority are lower case.
    /// </summary>
    public sealed class StudioRecord
    {
        #region ReadonlyFields
        private readonly string _id;
        private readonly string _title;
        private readonly string _status;
        private readonly string _severity;
        private readonly string _priority;
        private readonly string _owner;
        private readonly string _kind;
        private readonly string _provider;
        private readonly int _line;
        #endregion

        #region Getters
        public string Id => _id;
        public string Title => _title;
        public string Status => _status;
        public string Severity => _severity;
        public string Priority => _priority;
        public string Owner => _owner;
        public string Kind => _kind;
        public string Provider => _provider;
        /// <summary>Line number (1-based) of the table row.</summary>
        public int Line => _line;
        #endregion

        #region Constructor
        public StudioRecord(string id, string title, string status, string severity, string priority, string owner,
            string kind, string provider, int line)
        {
            _id = id;
            _title = title;
            _status = status;
            _severity = severity;
            _priority = priority;
            _owner = owner;
            _kind = kind;
            _provider = provider;
            _line = line;
        }
        #endregion

        #region Executes
        /// <summary>Rows with an ID and a status from every table of <paramref name="text"/>, first occurrence of an ID only.</summary>
        public static List<StudioRecord> ReadTables(string text, string titleColumn)
        {
            List<StudioRecord> records = new List<StudioRecord>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (MarkdownTable table in MarkdownText.Tables(text))
            {
                int id = table.Column("id");
                int status = table.Column("status");

                if (id < 0 || status < 0)
                    continue;

                int title = table.Column(titleColumn);
                int severity = table.Column("severity");
                int priority = table.Column("priority");
                int owner = table.Column("owner");
                int kind = table.Column("kind");
                int provider = table.Column("provider");

                foreach ((int line, List<string> cells) in table.Rows)
                {
                    string recordId = MarkdownTable.Cell(cells, id);

                    if (!MarkdownText.IsId(recordId) || !seen.Add(recordId))
                        continue;

                    records.Add(new StudioRecord(recordId, MarkdownTable.Cell(cells, title),
                        MarkdownTable.Cell(cells, status).ToLowerInvariant(), MarkdownTable.Cell(cells, severity).ToLowerInvariant(),
                        MarkdownTable.Cell(cells, priority).ToLowerInvariant(), MarkdownTable.Cell(cells, owner),
                        MarkdownTable.Cell(cells, kind), MarkdownTable.Cell(cells, provider), line));
                }
            }

            return records;
        }
        #endregion
    }
}
