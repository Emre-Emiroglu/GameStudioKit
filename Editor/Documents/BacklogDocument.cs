using System;
using System.Collections.Generic;
using System.Linq;

namespace GameStudioKit.Editor.Documents
{
    /// <summary>
    /// <c>Studio/Production/backlog.md</c>: milestones (<c>## Milestone: name — goal</c>), each with a summary table
    /// (<c>| ID | Task | Owner | Depends on | Status |</c>) and one <c>### ID Title</c> section per task.
    /// </summary>
    public sealed class BacklogDocument
    {
        #region Constants
        /// <summary>Location relative to the repository root.</summary>
        public const string RelativePath = "Studio/Production/backlog.md";
        private const string MilestonePrefix = "## Milestone:";
        #endregion

        #region ReadonlyFields
        private readonly List<BacklogMilestone> _milestones = new List<BacklogMilestone>();
        #endregion

        #region Getters
        /// <summary>Milestones in document order.</summary>
        public IReadOnlyList<BacklogMilestone> Milestones => _milestones;
        /// <summary>Every task of every milestone.</summary>
        public IEnumerable<BacklogTask> Tasks => _milestones.SelectMany(milestone => milestone.Tasks);
        /// <summary>
        /// The first milestone with a task that is not done or cut (the last milestone when all are finished);
        /// null when there are none.
        /// </summary>
        public BacklogMilestone CurrentMilestone =>
            _milestones.FirstOrDefault(milestone => milestone.Tasks.Any(task => task.IsOpen)) ?? _milestones.LastOrDefault();
        #endregion

        #region Executes
        /// <summary>Reads the backlog text; an empty or unrecognised document gives no milestones.</summary>
        public static BacklogDocument Parse(string text)
        {
            BacklogDocument document = new BacklogDocument();
            string[] lines = MarkdownText.Lines(text);
            Dictionary<string, MarkdownSection> sections = MarkdownText.IdSections(text, 3);
            List<(int line, string name, string goal)> headings = new List<(int line, string name, string goal)>();

            for (int index = 0; index < lines.Length; index++)
            {
                if (!lines[index].StartsWith(MilestonePrefix, StringComparison.Ordinal))
                    continue;

                string heading = lines[index].Substring(MilestonePrefix.Length).Trim();
                int dash = heading.IndexOf(" — ", StringComparison.Ordinal);
                headings.Add((index + 1, dash < 0 ? heading : heading.Substring(0, dash).Trim(),
                    dash < 0 ? string.Empty : heading.Substring(dash + 3).Trim()));
            }

            if (headings.Count == 0)
                headings.Add((0, string.Empty, string.Empty));

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < headings.Count; index++)
            {
                int start = headings[index].line;
                int end = index + 1 < headings.Count ? headings[index + 1].line : int.MaxValue;
                BacklogMilestone milestone = new BacklogMilestone(headings[index].name, headings[index].goal, start);

                foreach (MarkdownTable table in MarkdownText.Tables(text).Where(table => table.Line > start && table.Line < end))
                {
                    int id = table.Column("id");
                    int status = table.Column("status");

                    if (id < 0 || status < 0)
                        continue;

                    int title = table.Column("task");
                    int owner = table.Column("owner");
                    int depends = table.Column("depends on");

                    foreach ((int line, List<string> cells) in table.Rows)
                    {
                        string taskId = MarkdownTable.Cell(cells, id);

                        if (!MarkdownText.IsId(taskId) || !seen.Add(taskId))
                            continue;

                        sections.TryGetValue(taskId, out MarkdownSection section);
                        milestone.Add(new BacklogTask(taskId, MarkdownTable.Cell(cells, title), MarkdownTable.Cell(cells, owner),
                            ParseDependencies(MarkdownTable.Cell(cells, depends)), MarkdownTable.Cell(cells, status).ToLowerInvariant(),
                            milestone.Name, line, section));
                    }
                }

                if (milestone.Tasks.Count > 0 || !string.IsNullOrEmpty(milestone.Name))
                    document._milestones.Add(milestone);
            }

            return document;
        }

        /// <summary><c>todo</c> tasks whose dependencies are all done, in document order.</summary>
        public List<BacklogTask> ReadyTasks()
        {
            Dictionary<string, BacklogTask> byId = Tasks.ToDictionary(task => task.Id, StringComparer.Ordinal);

            return Tasks.Where(task => task.Status == BacklogTask.StatusTodo &&
                                       task.DependsOn.All(dependency =>
                                           byId.TryGetValue(dependency, out BacklogTask other) && other.Status == BacklogTask.StatusDone))
                .ToList();
        }
        #endregion

        #region Utilities
        private static List<string> ParseDependencies(string cell) =>
            cell.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries).Where(MarkdownText.IsId).ToList();
        #endregion
    }

    /// <summary>
    /// A milestone of the backlog and its tasks.
    /// </summary>
    public sealed class BacklogMilestone
    {
        #region ReadonlyFields
        private readonly string _name;
        private readonly string _goal;
        private readonly int _line;
        private readonly List<BacklogTask> _tasks = new List<BacklogTask>();
        #endregion

        #region Getters
        /// <summary>Milestone name; empty for tasks outside a milestone heading.</summary>
        public string Name => _name;
        /// <summary>Goal sentence after the dash.</summary>
        public string Goal => _goal;
        /// <summary>Line number (1-based) of the heading; 0 when there is none.</summary>
        public int Line => _line;
        /// <summary>Tasks in table order.</summary>
        public IReadOnlyList<BacklogTask> Tasks => _tasks;
        /// <summary>Tasks that count towards progress (all but cut).</summary>
        public int Total => _tasks.Count(task => task.Status != BacklogTask.StatusCut);
        /// <summary>Done tasks.</summary>
        public int Done => _tasks.Count(task => task.Status == BacklogTask.StatusDone);
        #endregion

        #region Constructor
        public BacklogMilestone(string name, string goal, int line)
        {
            _name = name;
            _goal = goal;
            _line = line;
        }
        #endregion

        #region Executes
        /// <summary>Number of tasks with <paramref name="status"/>.</summary>
        public int Count(string status) => _tasks.Count(task => task.Status == status);

        internal void Add(BacklogTask task) => _tasks.Add(task);
        #endregion
    }

    /// <summary>
    /// One backlog task: the summary row plus, when present, fields of its <c>### ID</c> section.
    /// </summary>
    public sealed class BacklogTask
    {
        #region Constants
        public const string StatusTodo = "todo";
        public const string StatusInProgress = "in-progress";
        public const string StatusReview = "review";
        public const string StatusDone = "done";
        public const string StatusBlocked = "blocked";
        public const string StatusCut = "cut";
        #endregion

        #region ReadonlyFields
        private readonly string _id;
        private readonly string _title;
        private readonly string _owner;
        private readonly List<string> _dependsOn;
        private readonly string _status;
        private readonly string _milestone;
        private readonly int _line;
        private readonly MarkdownSection _section;
        #endregion

        #region Getters
        /// <summary>Task ID, e.g. <c>CORE-03</c>.</summary>
        public string Id => _id;
        /// <summary>Short title from the summary table.</summary>
        public string Title => _title;
        /// <summary>Owner agent.</summary>
        public string Owner => _owner;
        /// <summary>IDs of the tasks this one depends on.</summary>
        public IReadOnlyList<string> DependsOn => _dependsOn;
        /// <summary>Status in lower case (<see cref="StatusTodo"/> …).</summary>
        public string Status => _status;
        /// <summary>Name of the milestone the task is listed under.</summary>
        public string Milestone => _milestone;
        /// <summary>Area prefix of the ID (<c>CORE</c>).</summary>
        public string Area => _id.Substring(0, _id.LastIndexOf('-'));
        /// <summary>Line (1-based) of the task's section, or of its table row when it has none.</summary>
        public int Line => _section?.Line ?? _line;
        /// <summary>Goal field of the section; empty without one.</summary>
        public string Goal => _section == null ? string.Empty : MarkdownText.Field(_section.Lines, "Goal");
        /// <summary>Refs field of the section; empty without one.</summary>
        public string Refs => _section == null ? string.Empty : MarkdownText.Field(_section.Lines, "Refs");
        /// <summary>Acceptance criteria (checkbox lines of the section), without the box.</summary>
        public List<string> AcceptanceCriteria => _section == null
            ? new List<string>()
            : _section.Lines.Select(line => line.Trim())
                .Where(line => line.StartsWith("- [", StringComparison.Ordinal) && line.Length > 6)
                .Select(line => (line[3] == 'x' || line[3] == 'X' ? "[x] " : "[ ] ") + MarkdownText.Clean(line.Substring(6)))
                .ToList();
        /// <summary>True unless the task is done or cut.</summary>
        public bool IsOpen => _status != StatusDone && _status != StatusCut;
        #endregion

        #region Constructor
        public BacklogTask(string id, string title, string owner, List<string> dependsOn, string status, string milestone,
            int line, MarkdownSection section)
        {
            _id = id;
            _title = title;
            _owner = owner;
            _dependsOn = dependsOn;
            _status = status;
            _milestone = milestone;
            _line = line;
            _section = section;
        }
        #endregion
    }
}
