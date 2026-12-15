using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameStudioKit.Editor.Documents;
using GameStudioKit.Editor.Installation;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace GameStudioKit.Editor.Windows
{
    /// <summary>
    /// Read-only overview of the studio (<c>Tools → GameStudioKit → Studio Dashboard</c>): phase and next step from
    /// <c>active.md</c>, key documents and gates, milestone progress, what waits for the Head of Studio (tasks in
    /// review, blocked tasks, urgent bugs, staged assets without provenance), the next ready tasks, bugs and assets.
    /// It never writes studio documents: buttons open a document at the right line or copy a command to paste into
    /// Claude Code.
    /// </summary>
    public sealed class StudioDashboardWindow : EditorWindow
    {
        #region Constants
        private const string MenuItem = "Tools/GameStudioKit/Studio Dashboard";
        private const string SetupMenuItem = "Tools/GameStudioKit/Studio Setup";
        private const string SyncMenuItem = "Tools/GameStudioKit/Sync Backlog to TaskManagement";
        private const string Name = "Studio Dashboard";
        private const float MinWidth = 460f;
        private const float MinHeight = 420f;
        private const float ButtonWidth = 64f;
        private const float WideButtonWidth = 150f;
        private const int ReadyTaskLimit = 5;
        private const int MilestoneTaskLimit = 40;
        private const string NotSetUpMessage = "The studio is not set up yet. Install it with Studio Setup, then start Claude Code in the repository root ('claude --agent producer') and run /studio-start.";
        private const string NoBacklogMessage = "No backlog yet: it is created by /backlog after the TDD gate.";
        private const string NothingWaitingMessage = "Nothing is waiting for you.";
        #endregion

        #region StaticReadonlyFields
        private static readonly string[] AssetStates = { "todo", "spec", "staged", "placeholder", "approved", "rejected" };
        private static readonly string[] SeverityOrder = { "critical", "major", "minor", "trivial" };
        private static readonly (string command, string tooltip)[] QuickCommands =
        {
            ("/studio-status", "Where the project stands"),
            ("/dev-task", "Next ready task"),
            ("/gate-check", "Review the current phase gate"),
            ("/bug", "Report a bug"),
            ("/qa-pass", "Milestone QA pass"),
            ("/playtest", "Plan or record a playtest")
        };
        #endregion

        #region Fields
        private string _repositoryRoot;
        private string _unityProjectRoot;
        private StudioSnapshot _snapshot;
        private string _error;
        private Vector2 _scroll;
        private readonly HashSet<string> _expandedMilestones = new HashSet<string>(StringComparer.Ordinal);
        private GUIStyle _wrapped;
        private GUIStyle _title;
        #endregion

        #region Core
        [MenuItem(MenuItem, false, 1000)]
        public static void ShowWindow()
        {
            StudioDashboardWindow window = GetWindow<StudioDashboardWindow>(Name);
            window.minSize = new Vector2(MinWidth, MinHeight);
        }

        private void OnEnable() => Refresh();

        private void OnFocus() => Refresh();

        private void OnGUI()
        {
            _wrapped ??= new GUIStyle(EditorStyles.label) { wordWrap = true, richText = false };
            _title ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 14 };

            DrawToolbar();

            if (!string.IsNullOrEmpty(_error))
            {
                EditorGUILayout.HelpBox(_error, MessageType.Error);

                return;
            }

            if (_snapshot == null)
                return;

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            if (_snapshot.NeedsSetup)
                DrawSetup();

            if (_snapshot.HasProfile)
            {
                DrawHeader();
                DrawWaiting();
                DrawBacklog();
                DrawBugsAndAssets();
                DrawDocuments();
            }

            EditorGUILayout.EndScrollView();
        }
        #endregion

        #region Drawing
        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(ButtonWidth)))
                    Refresh();

                if (GUILayout.Button("Setup…", EditorStyles.toolbarButton, GUILayout.Width(ButtonWidth)))
                    EditorApplication.ExecuteMenuItem(SetupMenuItem);
#if GAMESTUDIOKIT_TASKMANAGEMENT
                using (new EditorGUI.DisabledScope(_snapshot == null || !_snapshot.Exists(BacklogDocument.RelativePath)))
                {
                    if (GUILayout.Button(new GUIContent("Sync to TaskManagement", "Write the backlog into the TaskManagement project \"Studio Backlog\" (one-way)"),
                            EditorStyles.toolbarButton, GUILayout.Width(WideButtonWidth)))
                        EditorApplication.ExecuteMenuItem(SyncMenuItem);
                }
#endif
                GUILayout.FlexibleSpace();
                GUILayout.Label(_repositoryRoot ?? string.Empty, EditorStyles.miniLabel);
            }
        }

        private void DrawSetup()
        {
            EditorGUILayout.HelpBox(NotSetUpMessage, MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Open Studio Setup", GUILayout.Width(WideButtonWidth)))
                    EditorApplication.ExecuteMenuItem(SetupMenuItem);

                CopyButton("/studio-start", "Copy /studio-start", WideButtonWidth);
            }
        }

        private void DrawHeader()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                string studio = _snapshot.Profile("studio_name");
                GUILayout.Label(string.IsNullOrEmpty(studio) ? "Studio" : studio, _title);

                string details = string.Join(" · ", new[]
                {
                    Labelled("Head of Studio", _snapshot.Profile("head_of_studio")),
                    Labelled("stack", _snapshot.Profile("stack_profile")),
                    Labelled("testing", _snapshot.Profile("testing")),
                    Labelled("rigor", _snapshot.Profile("rigor"))
                }.Where(part => part.Length > 0));
                GUILayout.Label(details, EditorStyles.miniLabel);

                Field("Phase", _snapshot.Phase);
                Field("Focus", _snapshot.Focus);
                Field("Next step", _snapshot.NextStep);

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    OpenButton(StudioSnapshot.ActivePath, 1, "active.md");
                    OpenButton(StudioSnapshot.ProfilePath, 1, "Profile");
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                foreach ((string command, string tooltip) in QuickCommands)
                {
                    if (GUILayout.Button(new GUIContent(command, $"{tooltip} — copies the command"), EditorStyles.miniButton))
                        Copy(command);
                }
            }
        }

        private void DrawWaiting()
        {
            Section("Waiting for you");

            bool any = false;

            if (!string.IsNullOrEmpty(_snapshot.OpenDecisions))
            {
                any = true;
                Row($"Decisions: {_snapshot.OpenDecisions}", StudioSnapshot.ActivePath, 1, null, null);
            }

            foreach (BacklogTask task in _snapshot.Backlog.Tasks.Where(task => task.Status == BacklogTask.StatusReview))
            {
                any = true;
                Row($"{task.Id} {task.Title} — run its manual test", BacklogDocument.RelativePath, task.Line,
                    $"Manual test of {task.Id} passed — set it to done.", "Copy passed");
            }

            foreach (BacklogTask task in _snapshot.Backlog.Tasks.Where(task => task.Status == BacklogTask.StatusBlocked))
            {
                any = true;
                Row($"{task.Id} {task.Title} — blocked", BacklogDocument.RelativePath, task.Line, $"/dev-task {task.Id}",
                    "Copy /dev-task");
            }

            foreach (StudioRecord bug in _snapshot.Bugs.Urgent)
            {
                any = true;
                Row($"{bug.Id} {bug.Title} — {bug.Severity} {bug.Priority.ToUpperInvariant()}, {bug.Status}",
                    BugDocument.RelativePath, bug.Line, $"/dev-task {bug.Id}", "Copy /dev-task");
            }

            if (_snapshot.StagedWithoutProvenance.Count > 0)
            {
                any = true;
                Row($"Staged without provenance: {string.Join(", ", _snapshot.StagedWithoutProvenance)}", null, 0,
                    "/asset-review", "Copy /asset-review");
            }

            if (!any)
                GUILayout.Label(NothingWaitingMessage, EditorStyles.miniLabel);
        }

        private void DrawBacklog()
        {
            Section("Backlog");

            BacklogDocument backlog = _snapshot.Backlog;

            if (backlog.Milestones.Count == 0)
            {
                GUILayout.Label(NoBacklogMessage, EditorStyles.miniLabel);

                return;
            }

            BacklogMilestone current = backlog.CurrentMilestone;

            foreach (BacklogMilestone milestone in backlog.Milestones)
            {
                string key = milestone.Name;
                bool expanded = _expandedMilestones.Contains(key) || (ReferenceEquals(milestone, current) && !_expandedMilestones.Contains("!" + key));
                string label = string.IsNullOrEmpty(milestone.Name) ? "Tasks" : milestone.Name;

                using (new EditorGUILayout.HorizontalScope())
                {
                    bool next = EditorGUILayout.Foldout(expanded, $"{label}  {milestone.Done}/{milestone.Total}", true);

                    if (next != expanded)
                        ToggleMilestone(key, next, ReferenceEquals(milestone, current));

                    Rect bar = GUILayoutUtility.GetRect(120f, 16f, GUILayout.Width(160f));
                    EditorGUI.ProgressBar(bar, milestone.Total == 0 ? 0f : (float)milestone.Done / milestone.Total,
                        StatusCounts(milestone));
                }

                if (!expanded)
                    continue;

                using (new EditorGUI.IndentLevelScope())
                {
                    if (!string.IsNullOrEmpty(milestone.Goal))
                        EditorGUILayout.LabelField(milestone.Goal, _wrapped);

                    foreach (BacklogTask task in milestone.Tasks.Take(MilestoneTaskLimit))
                    {
                        string command = task.Status == BacklogTask.StatusTodo || task.Status == BacklogTask.StatusInProgress
                            ? $"/dev-task {task.Id}"
                            : null;
                        Row($"[{task.Status}] {task.Id} {task.Title} · {task.Owner}", BacklogDocument.RelativePath, task.Line,
                            command, command == null ? null : "Copy /dev-task");
                    }

                    if (milestone.Tasks.Count > MilestoneTaskLimit)
                        EditorGUILayout.LabelField($"… {milestone.Tasks.Count - MilestoneTaskLimit} more in the backlog", EditorStyles.miniLabel);
                }
            }

            List<BacklogTask> ready = backlog.ReadyTasks();

            if (ready.Count == 0)
                return;

            EditorGUILayout.Space(4f);
            GUILayout.Label("Ready to start", EditorStyles.miniBoldLabel);

            foreach (BacklogTask task in ready.Take(ReadyTaskLimit))
                Row($"{task.Id} {task.Title} · {task.Owner}", BacklogDocument.RelativePath, task.Line, $"/dev-task {task.Id}",
                    "Copy /dev-task");
        }

        private void DrawBugsAndAssets()
        {
            Section("Bugs and assets");

            List<StudioRecord> open = _snapshot.Bugs.Open.ToList();
            string bugs = open.Count == 0
                ? "No open bugs"
                : $"Open bugs: {open.Count} (" + string.Join(", ", SeverityOrder
                    .Select(severity => (severity, count: open.Count(bug => bug.Severity == severity)))
                    .Where(entry => entry.count > 0).Select(entry => $"{entry.count} {entry.severity}")) + ")";
            Row(bugs, _snapshot.Exists(BugDocument.RelativePath) ? BugDocument.RelativePath : null, 1, "/bug", "Copy /bug");

            AssetRow("Art", _snapshot.ArtAssets, AssetListDocument.ArtPath);
            AssetRow("Audio", _snapshot.AudioAssets, AssetListDocument.AudioPath);
        }

        private void DrawDocuments()
        {
            Section("Documents and gates");

            foreach ((string label, string path) in StudioSnapshot.KeyDocuments)
            {
                bool exists = _snapshot.Exists(path);

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(exists ? "✓" : "–", GUILayout.Width(16f));
                    GUILayout.Label(label, GUILayout.Width(90f));
                    GUILayout.Label(exists ? path : "not written yet", EditorStyles.miniLabel);
                    GUILayout.FlexibleSpace();

                    using (new EditorGUI.DisabledScope(!exists))
                        OpenButton(path, 1, "Open");
                }
            }

            string gates = _snapshot.Gates.Count == 0 ? "No gate records yet" : "Gates: " + string.Join(", ", _snapshot.Gates);
            GUILayout.Label(gates, EditorStyles.miniLabel);
        }
        #endregion

        #region Utilities
        private void Refresh()
        {
            try
            {
                _unityProjectRoot = Directory.GetParent(Application.dataPath)?.FullName;
                _repositoryRoot = StudioPaths.FindRepositoryRoot(_unityProjectRoot);
                _snapshot = StudioSnapshot.Load(_repositoryRoot, _unityProjectRoot);
                _error = null;
            }
            catch (Exception exception)
            {
                _snapshot = null;
                _error = $"Could not read the studio documents: {exception.Message}";
            }

            Repaint();
        }

        private void ToggleMilestone(string key, bool expanded, bool isCurrent)
        {
            if (isCurrent)
            {
                if (expanded)
                    _expandedMilestones.Remove("!" + key);
                else
                    _expandedMilestones.Add("!" + key);

                return;
            }

            if (expanded)
                _expandedMilestones.Add(key);
            else
                _expandedMilestones.Remove(key);
        }

        private void AssetRow(string label, AssetListDocument list, string path)
        {
            if (list.Assets.Count == 0)
            {
                Row($"{label}: no asset list yet", null, 0, null, null);

                return;
            }

            string counts = string.Join(", ", AssetStates.Select(state => (state, count: list.Count(state)))
                .Where(entry => entry.count > 0).Select(entry => $"{entry.count} {entry.state}"));
            bool staged = list.Count("staged") > 0;
            Row($"{label}: {list.Assets.Count} assets ({counts})", path, 1, staged ? "/asset-review" : "/generate-asset",
                staged ? "Copy /asset-review" : "Copy /generate-asset");
        }

        private void Row(string text, string path, int line, string command, string commandLabel)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(text, _wrapped);

                if (!string.IsNullOrEmpty(path))
                    OpenButton(path, line, "Open");

                if (!string.IsNullOrEmpty(command))
                    CopyButton(command, commandLabel, 120f);
            }
        }

        private void OpenButton(string relativePath, int line, string label)
        {
            if (!GUILayout.Button(new GUIContent(label, relativePath), EditorStyles.miniButton, GUILayout.Width(ButtonWidth)))
                return;

            string path = _snapshot.FullPath(relativePath);

            if (!File.Exists(path))
            {
                ShowNotification(new GUIContent($"{relativePath} does not exist yet"));

                return;
            }

            if (!InternalEditorUtility.OpenFileAtLineExternal(path, Mathf.Max(1, line)))
                EditorUtility.OpenWithDefaultApp(path);
        }

        private void CopyButton(string command, string label, float width)
        {
            if (GUILayout.Button(new GUIContent(label, command), EditorStyles.miniButton, GUILayout.Width(width)))
                Copy(command);
        }

        private void Copy(string command)
        {
            EditorGUIUtility.systemCopyBuffer = command;
            ShowNotification(new GUIContent($"Copied: {command}"));
        }

        private void Field(string label, string value)
        {
            if (string.IsNullOrEmpty(value))
                return;

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(label, EditorStyles.boldLabel, GUILayout.Width(72f));
                EditorGUILayout.LabelField(value, _wrapped);
            }
        }

        private static void Section(string title)
        {
            EditorGUILayout.Space(8f);
            GUILayout.Label(title, EditorStyles.boldLabel);
        }

        private static string Labelled(string label, string value) => string.IsNullOrEmpty(value) ? string.Empty : $"{label}: {value}";

        private static string StatusCounts(BacklogMilestone milestone) =>
            string.Join(" · ", new[] { BacklogTask.StatusInProgress, BacklogTask.StatusReview, BacklogTask.StatusBlocked, BacklogTask.StatusTodo }
                .Select(status => (status, count: milestone.Count(status)))
                .Where(entry => entry.count > 0).Select(entry => $"{entry.count} {entry.status}"));
        #endregion
    }
}
