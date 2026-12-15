using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace GameStudioKit.Editor.Documents
{
    /// <summary>
    /// One-way mapping of <c>Studio/Production/backlog.md</c> onto TaskManagement tasks. The backlog stays the
    /// single source of truth; a sync rewrites the tasks of one dedicated TaskManagement project. Unity-free so the
    /// rules can be tested; the asset work lives in the optional <c>GameStudioKit.Editor.TaskManagement</c>
    /// assembly.
    /// <list type="bullet">
    /// <item>Status: todo → ToDo; in-progress, review, blocked → InProgress; done → Done; cut → no task.</item>
    /// <item>Priority: review and blocked → High (they wait for someone), the current milestone → Normal,
    /// later or finished milestones → Low.</item>
    /// <item>Title <c>ID title</c>; category = milestone (or the ID's area); assignee = owner agent; the description
    /// carries goal, refs, acceptance criteria, dependencies and the studio status.</item>
    /// <item>Tasks are matched by asset name = task ID. A synced task the backlog no longer lists (or cut) is
    /// deleted; assets whose name is not a task ID (added by hand in the window) are left alone.</item>
    /// </list>
    /// </summary>
    public static class BacklogTaskMapping
    {
        #region Constants
        /// <summary>Name of the TaskManagement project the backlog is synced into.</summary>
        public const string ProjectName = "Studio Backlog";
        /// <summary>Last line of every synced description.</summary>
        public const string Footer = "Synced from Studio/Production/backlog.md by GameStudioKit — edit the backlog, not this task.";
        #endregion

        #region Executes
        /// <summary>Plans the sync of <paramref name="backlog"/> against the tasks the project already has.</summary>
        /// <param name="backlog">The parsed backlog.</param>
        /// <param name="existing">Tasks in the sync project, keyed by asset name.</param>
        public static List<TaskSyncAction> Plan(BacklogDocument backlog, IReadOnlyDictionary<string, SyncedTask> existing)
        {
            List<TaskSyncAction> actions = new List<TaskSyncAction>();
            HashSet<string> wanted = new HashSet<string>(StringComparer.Ordinal);
            BacklogMilestone current = backlog.CurrentMilestone;

            foreach (BacklogMilestone milestone in backlog.Milestones)
            {
                bool isCurrent = ReferenceEquals(milestone, current) && milestone.Tasks.Any(task => task.IsOpen);

                foreach (BacklogTask task in milestone.Tasks)
                {
                    if (task.Status == BacklogTask.StatusCut)
                        continue;

                    SyncedTask desired = ToSyncedTask(task, isCurrent);
                    wanted.Add(task.Id);

                    if (!existing.TryGetValue(task.Id, out SyncedTask present))
                        actions.Add(new TaskSyncAction(TaskSyncKind.Create, task.Id, desired));
                    else
                        actions.Add(new TaskSyncAction(present.Equals(desired) ? TaskSyncKind.Unchanged : TaskSyncKind.Update,
                            task.Id, desired));
                }
            }

            foreach (string name in existing.Keys.OrderBy(name => name, StringComparer.Ordinal))
            {
                if (wanted.Contains(name))
                    continue;

                actions.Add(new TaskSyncAction(MarkdownText.IsId(name) ? TaskSyncKind.Delete : TaskSyncKind.Keep, name,
                    existing[name]));
            }

            return actions;
        }

        /// <summary>TaskManagement status for a backlog status.</summary>
        public static TaskSyncStatus MapStatus(string status)
        {
            switch (status)
            {
                case BacklogTask.StatusDone:
                    return TaskSyncStatus.Done;
                case BacklogTask.StatusInProgress:
                case BacklogTask.StatusReview:
                case BacklogTask.StatusBlocked:
                    return TaskSyncStatus.InProgress;
                default:
                    return TaskSyncStatus.ToDo;
            }
        }

        /// <summary>The task as it should look after a sync.</summary>
        public static SyncedTask ToSyncedTask(BacklogTask task, bool inCurrentMilestone)
        {
            TaskSyncPriority priority = task.Status == BacklogTask.StatusReview || task.Status == BacklogTask.StatusBlocked
                ? TaskSyncPriority.High
                : inCurrentMilestone && task.IsOpen ? TaskSyncPriority.Normal : TaskSyncPriority.Low;

            return new SyncedTask(string.IsNullOrEmpty(task.Title) ? task.Id : $"{task.Id} {task.Title}", Describe(task),
                MapStatus(task.Status), priority, string.IsNullOrEmpty(task.Milestone) ? task.Area : task.Milestone,
                task.Owner, string.Empty);
        }
        #endregion

        #region Utilities
        private static string Describe(BacklogTask task)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(task.Id).Append(" · studio status: ").Append(string.IsNullOrEmpty(task.Status) ? "—" : task.Status);

            if (!string.IsNullOrEmpty(task.Milestone))
                builder.Append(" · milestone: ").Append(task.Milestone);

            builder.Append('\n');

            if (!string.IsNullOrEmpty(task.Goal))
                builder.Append("Goal: ").Append(task.Goal).Append('\n');

            if (!string.IsNullOrEmpty(task.Refs))
                builder.Append("Refs: ").Append(task.Refs).Append('\n');

            List<string> criteria = task.AcceptanceCriteria;

            if (criteria.Count > 0)
            {
                builder.Append("Acceptance:\n");

                foreach (string criterion in criteria)
                    builder.Append(criterion).Append('\n');
            }

            if (task.DependsOn.Count > 0)
                builder.Append("Depends on: ").Append(string.Join(", ", task.DependsOn)).Append('\n');

            return builder.Append(Footer).ToString();
        }
        #endregion
    }

    /// <summary>Mirrors <c>TaskManagement.Editor.Enums.TaskStatus</c> (same order).</summary>
    public enum TaskSyncStatus
    {
        ToDo,
        InProgress,
        Done
    }

    /// <summary>Mirrors <c>TaskManagement.Editor.Enums.TaskPriority</c> (same order).</summary>
    public enum TaskSyncPriority
    {
        Low,
        Normal,
        High
    }

    /// <summary>What a sync does to one task asset.</summary>
    public enum TaskSyncKind
    {
        /// <summary>Asset created for a new backlog task.</summary>
        Create,
        /// <summary>Asset fields rewritten from the backlog.</summary>
        Update,
        /// <summary>Already matches the backlog.</summary>
        Unchanged,
        /// <summary>Synced asset whose task was removed from the backlog or cut.</summary>
        Delete,
        /// <summary>Asset not created by the sync (its name is not a task ID): left alone.</summary>
        Keep
    }

    /// <summary>
    /// The fields of a TaskManagement task, independent of the TaskManagement assembly.
    /// </summary>
    public readonly struct SyncedTask : IEquatable<SyncedTask>
    {
        #region ReadonlyFields
        private readonly string _title;
        private readonly string _description;
        private readonly TaskSyncStatus _status;
        private readonly TaskSyncPriority _priority;
        private readonly string _category;
        private readonly string _assignee;
        private readonly string _dueDate;
        #endregion

        #region Getters
        public string Title => _title;
        public string Description => _description;
        public TaskSyncStatus Status => _status;
        public TaskSyncPriority Priority => _priority;
        public string Category => _category;
        public string Assignee => _assignee;
        public string DueDate => _dueDate;
        #endregion

        #region Constructor
        public SyncedTask(string title, string description, TaskSyncStatus status, TaskSyncPriority priority, string category,
            string assignee, string dueDate)
        {
            _title = title ?? string.Empty;
            _description = description ?? string.Empty;
            _status = status;
            _priority = priority;
            _category = category ?? string.Empty;
            _assignee = assignee ?? string.Empty;
            _dueDate = dueDate ?? string.Empty;
        }
        #endregion

        #region Core
        public bool Equals(SyncedTask other) =>
            _title == other._title && _description == other._description && _status == other._status &&
            _priority == other._priority && _category == other._category && _assignee == other._assignee &&
            _dueDate == other._dueDate;

        public override bool Equals(object obj) => obj is SyncedTask other && Equals(other);

        public override int GetHashCode() => (_title, _status, _priority).GetHashCode();
        #endregion
    }

    /// <summary>
    /// One planned change to the sync project.
    /// </summary>
    public readonly struct TaskSyncAction
    {
        #region ReadonlyFields
        private readonly TaskSyncKind _kind;
        private readonly string _name;
        private readonly SyncedTask _task;
        #endregion

        #region Getters
        public TaskSyncKind Kind => _kind;
        /// <summary>Asset name (the task ID for synced tasks).</summary>
        public string Name => _name;
        /// <summary>Desired fields (create/update/unchanged) or the current ones (delete/keep).</summary>
        public SyncedTask Task => _task;
        #endregion

        #region Constructor
        public TaskSyncAction(TaskSyncKind kind, string name, SyncedTask task)
        {
            _kind = kind;
            _name = name;
            _task = task;
        }
        #endregion

        #region Core
        public override string ToString() => $"{_kind} {_name}";
        #endregion
    }
}
