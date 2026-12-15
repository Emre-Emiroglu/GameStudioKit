using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace GameStudioKit.Editor.Documents
{
    /// <summary>
    /// Small helpers for reading the studio's Markdown documents: tables, YAML front matter and ID'd sections.
    /// The documents are written by agents from the package's templates, so the readers are lenient: anything
    /// they do not recognise is skipped, never an error.
    /// </summary>
    public static class MarkdownText
    {
        #region ReadonlyFields
        private static readonly Regex IdPattern = new Regex(@"^[A-Z][A-Z0-9]*-\d+$", RegexOptions.Compiled);
        private static readonly char[] LineBreaks = { '\n' };
        #endregion

        #region Executes
        /// <summary>Splits <paramref name="text"/> into lines without line terminators.</summary>
        public static string[] Lines(string text) =>
            string.IsNullOrEmpty(text) ? Array.Empty<string>() : text.Replace("\r\n", "\n").Split(LineBreaks);

        /// <summary>True for IDs such as <c>CORE-03</c>, <c>BUG-001</c> or <c>ART-012</c>.</summary>
        public static bool IsId(string value) => !string.IsNullOrEmpty(value) && IdPattern.IsMatch(value);

        /// <summary>Removes Markdown emphasis and code marks and trims the value.</summary>
        public static string Clean(string value) =>
            string.IsNullOrEmpty(value) ? string.Empty : value.Replace("`", string.Empty).Replace("**", string.Empty).Trim();

        /// <summary>Every Markdown table in <paramref name="text"/>, with the line number (1-based) of each row.</summary>
        public static List<MarkdownTable> Tables(string text)
        {
            List<MarkdownTable> tables = new List<MarkdownTable>();
            string[] lines = Lines(text);
            int index = 0;

            while (index < lines.Length - 1)
            {
                string header = lines[index].Trim();
                string separator = lines[index + 1].Trim();

                if (!header.StartsWith("|", StringComparison.Ordinal) || !IsSeparator(separator))
                {
                    index++;
                    continue;
                }

                MarkdownTable table = new MarkdownTable(index + 1, SplitRow(header));
                index += 2;

                while (index < lines.Length && lines[index].Trim().StartsWith("|", StringComparison.Ordinal))
                {
                    table.AddRow(index + 1, SplitRow(lines[index].Trim()));
                    index++;
                }

                tables.Add(table);
            }

            return tables;
        }

        /// <summary>
        /// Flat values of a YAML front matter block (<c>---</c> … <c>---</c>): scalars and inline lists by
        /// dotted key (<c>approvals.commits</c>); comments and quotes removed. Empty when there is none.
        /// </summary>
        public static Dictionary<string, string> FrontMatter(string text)
        {
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
            string[] lines = Lines(text);

            if (lines.Length == 0 || lines[0].Trim() != "---")
                return values;

            List<(int indent, string key)> stack = new List<(int indent, string key)>();

            for (int index = 1; index < lines.Length; index++)
            {
                string line = lines[index];

                if (line.Trim() == "---")
                    break;

                if (line.TrimStart().StartsWith("#", StringComparison.Ordinal))
                    continue;

                int comment = line.IndexOf(" #", StringComparison.Ordinal);
                string content = (comment >= 0 ? line.Substring(0, comment) : line).TrimEnd();
                int colon = content.IndexOf(':');

                if (content.Trim().Length == 0 || colon < 0)
                    continue;

                int indent = content.Length - content.TrimStart().Length;
                string key = content.Substring(0, colon).Trim();
                string value = content.Substring(colon + 1).Trim().Trim('"', '\'');

                while (stack.Count > 0 && stack[stack.Count - 1].indent >= indent)
                    stack.RemoveAt(stack.Count - 1);

                List<string> parts = stack.ConvertAll(entry => entry.key);
                parts.Add(key);

                if (value.Length > 0)
                    values[string.Join(".", parts)] = value;
                else
                    stack.Add((indent, key));
            }

            return values;
        }

        /// <summary>
        /// Sections that start with a heading of <paramref name="level"/> followed by an ID
        /// (<c>### CORE-03 Title</c>), up to the next heading of the same or a higher level.
        /// </summary>
        public static Dictionary<string, MarkdownSection> IdSections(string text, int level)
        {
            Dictionary<string, MarkdownSection> sections = new Dictionary<string, MarkdownSection>(StringComparer.Ordinal);
            string[] lines = Lines(text);
            string prefix = new string('#', level) + " ";
            MarkdownSection current = null;

            for (int index = 0; index < lines.Length; index++)
            {
                string line = lines[index];
                int headingLevel = HeadingLevel(line);

                if (headingLevel > 0 && headingLevel <= level)
                {
                    current = null;

                    if (headingLevel == level && line.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        string rest = line.Substring(prefix.Length).Trim();
                        int space = rest.IndexOf(' ');
                        string id = space < 0 ? rest : rest.Substring(0, space);

                        if (IsId(id) && !sections.ContainsKey(id))
                        {
                            current = new MarkdownSection(id, space < 0 ? string.Empty : rest.Substring(space + 1).Trim(), index + 1);
                            sections[id] = current;
                        }
                    }

                    continue;
                }

                current?.AddLine(line);
            }

            return sections;
        }

        /// <summary>Number of leading '#' of a heading line, or 0.</summary>
        public static int HeadingLevel(string line)
        {
            int count = 0;

            while (count < line.Length && line[count] == '#')
                count++;

            return count > 0 && count < line.Length && line[count] == ' ' ? count : 0;
        }

        /// <summary>
        /// Value of a bold field line such as <c>- **Goal:** text</c>; empty when the field is missing. Several
        /// fields on one line (<c>**Severity:** major · **Priority:** P1</c>) end where the next bold field starts.
        /// </summary>
        public static string Field(IEnumerable<string> lines, string name)
        {
            string marker = "**" + name + ":**";

            foreach (string line in lines)
            {
                int start = line.IndexOf(marker, StringComparison.Ordinal);

                if (start < 0)
                    continue;

                string value = line.Substring(start + marker.Length);
                int next = value.IndexOf(" · **", StringComparison.Ordinal);

                return Clean(next >= 0 ? value.Substring(0, next) : value);
            }

            return string.Empty;
        }
        #endregion

        #region Utilities
        private static bool IsSeparator(string line)
        {
            if (!line.StartsWith("|", StringComparison.Ordinal) || line.IndexOf('-') < 0)
                return false;

            foreach (char character in line)
            {
                if (character != '|' && character != '-' && character != ':' && character != ' ')
                    return false;
            }

            return true;
        }

        private static List<string> SplitRow(string line)
        {
            string trimmed = line.Trim().Trim('|');
            List<string> cells = new List<string>();

            foreach (string cell in trimmed.Split('|'))
                cells.Add(cell.Trim());

            return cells;
        }
        #endregion
    }

    /// <summary>
    /// A Markdown table: lower-case headers and rows of cells, each row with its line number.
    /// </summary>
    public sealed class MarkdownTable
    {
        #region ReadonlyFields
        private readonly int _line;
        private readonly List<string> _headers;
        private readonly List<(int line, List<string> cells)> _rows = new List<(int line, List<string> cells)>();
        #endregion

        #region Getters
        /// <summary>Line number (1-based) of the header row.</summary>
        public int Line => _line;
        /// <summary>Header cells, lower case.</summary>
        public IReadOnlyList<string> Headers => _headers;
        /// <summary>Data rows with their line numbers.</summary>
        public IReadOnlyList<(int line, List<string> cells)> Rows => _rows;
        #endregion

        #region Constructor
        public MarkdownTable(int line, List<string> headers)
        {
            _line = line;
            _headers = headers.ConvertAll(header => MarkdownText.Clean(header).ToLowerInvariant());
        }
        #endregion

        #region Executes
        /// <summary>Index of the column named <paramref name="header"/> (case-insensitive), or -1.</summary>
        public int Column(string header) => _headers.IndexOf(header.ToLowerInvariant());

        /// <summary>Cleaned cell of <paramref name="row"/> in <paramref name="column"/>; empty when out of range.</summary>
        public static string Cell(List<string> row, int column) =>
            column >= 0 && column < row.Count ? MarkdownText.Clean(row[column]) : string.Empty;

        internal void AddRow(int line, List<string> cells) => _rows.Add((line, cells));
        #endregion
    }

    /// <summary>
    /// A section of a document that starts with an ID'd heading.
    /// </summary>
    public sealed class MarkdownSection
    {
        #region ReadonlyFields
        private readonly string _id;
        private readonly string _title;
        private readonly int _line;
        private readonly List<string> _lines = new List<string>();
        #endregion

        #region Getters
        /// <summary>The ID from the heading.</summary>
        public string Id => _id;
        /// <summary>Heading text after the ID.</summary>
        public string Title => _title;
        /// <summary>Line number (1-based) of the heading.</summary>
        public int Line => _line;
        /// <summary>Lines of the section body.</summary>
        public IReadOnlyList<string> Lines => _lines;
        #endregion

        #region Constructor
        public MarkdownSection(string id, string title, int line)
        {
            _id = id;
            _title = title;
            _line = line;
        }
        #endregion

        #region Executes
        internal void AddLine(string line) => _lines.Add(line);
        #endregion
    }
}
