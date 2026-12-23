using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameStudioKit.Editor.Documents;
using GameStudioKit.Editor.Installation;
using GameStudioKit.Editor.Live;
using GameStudioKit.Editor.Windows.Floor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace GameStudioKit.Editor.Windows
{
    /// <summary>
    /// Live floor plan of the studio (<c>Tools → GameStudioKit → Studio Floor</c>): one room per department, one desk
    /// per agent, who works, who waits for the Head of Studio, who hands work to whom, and the latest events.
    /// It shows what the <c>live-event</c> hook logs; the chat tab writes to a running session when it is turned on.
    /// </summary>
    public sealed class StudioFloorWindow : EditorWindow
    {
        #region Constants
        private const string MenuItem = "Tools/GameStudioKit/Studio Floor";
        private const string SetupMenuItem = "Tools/GameStudioKit/Studio Setup";
        private const string DashboardMenuItem = "Tools/GameStudioKit/Studio Dashboard";
        private const string Name = "Studio Floor";
        private const string LiveCommand = "studio_hooks.py\\\" live-event";
        private const string AnimatePreference = "GameStudioKit.StudioFloor.Animate";
        private const float MinWidth = 420f;
        private const float MinHeight = 420f;
        private const float Gap = 6f;
        private const float PanelHeight = 240f;
        private const float ButtonWidth = 80f;
        private const double PollSeconds = 0.5;
        private const double DocumentSeconds = 10;
        private const double FrameSeconds = 1.0 / 30.0;
        private const string NotRegisteredMessage = "Live events are not registered in .claude/settings.json, so the floor stays empty. Open Studio Setup, keep \"Register studio hooks\" on, install, then restart Claude Code.";
        private const string NoEventsMessage = "No live events yet. Start a Claude Code session in the repository root (desktop app or terminal); the hooks need Python 3 on the PATH.";
        #endregion

        #region StaticReadonlyFields
        private static readonly string[] Tabs = { "Events", "Chat" };
        private static readonly Color WaitingColor = new Color(0.98f, 0.72f, 0.16f);
        #endregion

        #region Fields
        [SerializeField] private string _selected = "producer";
        [SerializeField] private string _draft = string.Empty;
        [SerializeField] private int _tab;
        private string _repositoryRoot;
        private string _unityProjectRoot;
        private LiveEventLog _log;
        private StudioFloor _floor;
        private FloorView _view;
        private ChatPanel _chat;
        private HashSet<string> _approvedGates;
        private double _nextFrame;
        private StudioSnapshot _snapshot;
        private readonly Dictionary<string, WorkItem> _workItems = new Dictionary<string, WorkItem>(StringComparer.Ordinal);
        private bool _registered;
        private string _error;
        private double _nextPoll;
        private double _nextDocuments;
        private DateTime _now;
        private Vector2 _roomScroll;
        private Vector2 _detailScroll;
        private Vector2 _feedScroll;
        private GUIStyle _wrapped;
        #endregion

        #region Core
        [MenuItem(MenuItem, false, 1001)]
        public static void ShowWindow()
        {
            StudioFloorWindow window = GetWindow<StudioFloorWindow>(Name);
            window.minSize = new Vector2(MinWidth, MinHeight);
        }

        private void OnEnable()
        {
            _unityProjectRoot = Directory.GetParent(Application.dataPath)?.FullName;
            _repositoryRoot = StudioPaths.FindRepositoryRoot(_unityProjectRoot);
            _log = new LiveEventLog(_repositoryRoot);
            _floor = new StudioFloor();
            _view = new FloorView { Animate = EditorPrefs.GetBool(AnimatePreference, true) };
            _chat = new ChatPanel(_repositoryRoot) { Draft = _draft };
            EditorApplication.update += OnEditorUpdate;
            _now = DateTime.UtcNow;
            ReadDocuments();
            Poll();
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            _view?.Dispose();
        }

        private void OnFocus()
        {
            if (_repositoryRoot != null)
                ReadDocuments();
        }

        // Runs about ten times a second while the window is visible.
        private void OnInspectorUpdate()
        {
            double time = EditorApplication.timeSinceStartup;

            if (time < _nextPoll)
            {
                if (_view.Animate && _floor.Agents.Any(agent => _floor.StateOf(agent, _now) != LiveAgentState.Idle))
                    Repaint();

                return;
            }

            _nextPoll = time + PollSeconds;

            if (time >= _nextDocuments)
            {
                _nextDocuments = time + DocumentSeconds;
                ReadDocuments();
            }

            Poll();
            Repaint();
        }

        // Smooth frames only while somebody walks or the studio celebrates.
        private void OnEditorUpdate()
        {
            if (!_view.IsMoving || EditorApplication.timeSinceStartup < _nextFrame)
                return;

            _nextFrame = EditorApplication.timeSinceStartup + FrameSeconds;
            Repaint();
        }

        private void OnGUI()
        {
            BuildStyles();
            DrawToolbar();

            if (!string.IsNullOrEmpty(_error))
                EditorGUILayout.HelpBox(_error, MessageType.Error);

            DrawMessages();
            DrawWaiting();

            _roomScroll = EditorGUILayout.BeginScrollView(_roomScroll);
            // Room for the vertical scroll bar, so its appearance does not change the layout.
            _selected = _view.Draw(_floor, _now, position.width - 20f, _selected, IsModuleOff) ?? _selected;
            EditorGUILayout.EndScrollView();
            _view.DrawCelebration(GUILayoutUtility.GetLastRect());

            using (new EditorGUILayout.HorizontalScope(GUILayout.Height(PanelHeight)))
            {
                float half = Mathf.Floor(position.width * 0.5f) - Gap;
                DrawDetail(half);
                DrawSide(half);
            }
        }
        #endregion

        #region Drawing
        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Dashboard", EditorStyles.toolbarButton, GUILayout.Width(ButtonWidth)))
                    EditorApplication.ExecuteMenuItem(DashboardMenuItem);

                if (GUILayout.Button("Setup…", EditorStyles.toolbarButton, GUILayout.Width(ButtonWidth)))
                    EditorApplication.ExecuteMenuItem(SetupMenuItem);

                bool animate = GUILayout.Toggle(_view.Animate, new GUIContent("Animate", "Off: everyone stays at their desk and nothing moves"),
                    EditorStyles.toolbarButton, GUILayout.Width(ButtonWidth));

                if (animate != _view.Animate)
                {
                    _view.Animate = animate;
                    EditorPrefs.SetBool(AnimatePreference, animate);
                }

                GUILayout.FlexibleSpace();

                int working = _floor.Agents.Count(agent => _floor.StateOf(agent, _now) == LiveAgentState.Working);
                GUILayout.Label($"{working} working · {_floor.Waiting(_now).Count} waiting for you", EditorStyles.miniLabel);
            }
        }

        private void DrawMessages()
        {
            if (!_registered)
                EditorGUILayout.HelpBox(NotRegisteredMessage, MessageType.Warning);
            else if (_floor.Feed.Count == 0)
                EditorGUILayout.HelpBox(NoEventsMessage, MessageType.Info);
        }

        private void DrawWaiting()
        {
            foreach (LiveAgent agent in _floor.Waiting(_now))
            {
                Rect row = EditorGUILayout.GetControlRect(false, 22f);
                EditorGUI.DrawRect(row, WithAlpha(WaitingColor, 0.25f));
                EditorGUI.DrawRect(new Rect(row.x, row.y, 3f, row.height), WaitingColor);

                Rect label = new Rect(row.x + 8f, row.y + 2f, row.width - 24f - ButtonWidth, row.height - 4f);
                string text = $"{agent.Name}: {agent.Activity} ({Ago(agent.LastEvent)})";
                GUI.Label(label, new GUIContent(text, text), EditorStyles.boldLabel);

                if (GUI.Button(new Rect(row.xMax - ButtonWidth - 4f, row.y + 2f, ButtonWidth, row.height - 4f), "Show", EditorStyles.miniButton))
                    _selected = agent.Name;
            }
        }

        private void DrawDetail(float width)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(width), GUILayout.ExpandHeight(true)))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(_selected, EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();

                    string file = $".claude/agents/{_selected}.md";

                    if (File.Exists(StudioPaths.ToAbsolute(_repositoryRoot, file)))
                        OpenButton(file, 1, "Agent file");
                }

                _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);
                List<LiveAgent> present = _floor.At(_selected, _now);

                if (present.Count == 0)
                    GUILayout.Label("Not called yet.", _wrapped);

                // Every active instance, or only the latest one when nobody is active.
                foreach (LiveAgent agent in present.Where((instance, index) => index == 0 || _floor.StateOf(instance, _now) != LiveAgentState.Idle))
                    DrawInstance(agent);

                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawInstance(LiveAgent agent)
        {
            GUILayout.Label($"{StateLabel(_floor.StateOf(agent, _now))} · {Ago(agent.LastEvent)}", EditorStyles.miniBoldLabel);
            GUILayout.Label(agent.Activity, _wrapped);

            if (agent.Assignment.Length > 0)
                GUILayout.Label($"Assignment: {agent.Assignment}", _wrapped);

            if (agent.DelegatedBy.Length > 0)
                GUILayout.Label($"From: {agent.DelegatedBy}", _wrapped);

            foreach (string id in agent.Ids)
            {
                if (!_workItems.TryGetValue(id, out WorkItem item))
                    continue;

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label($"{id} {item.Title} [{item.Status}]", _wrapped);
                    OpenButton(item.Path, item.Line, "Open");
                }
            }

            EditorGUILayout.Space(6f);
        }

        private void DrawSide(float width)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(width), GUILayout.ExpandHeight(true)))
            {
                _tab = GUILayout.Toolbar(_tab, Tabs, EditorStyles.miniButton);

                if (_tab == 0)
                {
                    DrawFeed(width);

                    return;
                }

                string notice = _chat.Draw(_selected);
                _draft = _chat.Draft;

                if (notice != null)
                    ShowNotification(new GUIContent(notice));
            }
        }

        private void DrawFeed(float width)
        {
            _feedScroll = EditorGUILayout.BeginScrollView(_feedScroll);

            for (int index = _floor.Feed.Count - 1; index >= 0; index--)
            {
                LiveFeedEntry entry = _floor.Feed[index];
                string mark = entry.State == LiveAgentState.Waiting ? "! " : string.Empty;
                string text = $"{entry.Time.ToLocalTime():HH:mm:ss}  {mark}{entry.Agent}: {entry.Text}";

                if (GUILayout.Button(new GUIContent(text, text), EditorStyles.miniLabel, GUILayout.MaxWidth(width - 48f)))
                    _selected = entry.Agent;
            }

            EditorGUILayout.EndScrollView();
        }
        #endregion

        #region Utilities
        private void Poll()
        {
            // The layout and repaint passes of one frame must see the same clock and the same agents.
            _now = DateTime.UtcNow;

            try
            {
                foreach (LiveEvent liveEvent in _log.ReadNew())
                    _floor.Apply(liveEvent);

                foreach (LiveHandoff handoff in _floor.TakeHandoffs())
                    _view.Add(handoff, _now);

                _chat.Poll(_floor, _now);

                _error = null;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                _error = $"Could not read the live events: {exception.Message}";
            }
        }

        private void ReadDocuments()
        {
            try
            {
                string settings = StudioPaths.ToAbsolute(_repositoryRoot, SettingsMerge.RelativePath);
                _registered = File.Exists(settings) && File.ReadAllText(settings).Contains(LiveCommand);
                _snapshot = StudioSnapshot.Load(_repositoryRoot, _unityProjectRoot);
                _workItems.Clear();

                foreach (BacklogTask task in _snapshot.Backlog.Tasks)
                    _workItems[task.Id] = new WorkItem(task.Title, task.Status, BacklogDocument.RelativePath, task.Line);

                AddWorkItems(_snapshot.Bugs.Bugs, BugDocument.RelativePath);
                AddWorkItems(_snapshot.ArtAssets.Assets, AssetListDocument.ArtPath);
                AddWorkItems(_snapshot.AudioAssets.Assets, AssetListDocument.AudioPath);
                CelebrateNewGates();
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // A document is being written: the next read, in a few seconds, gets it.
            }
        }

        private void CelebrateNewGates()
        {
            // The first read only learns which gates passed earlier.
            string passed = _approvedGates == null ? null : _snapshot.ApprovedGates.FirstOrDefault(gate => !_approvedGates.Contains(gate));
            _approvedGates = new HashSet<string>(_snapshot.ApprovedGates, StringComparer.Ordinal);

            if (passed != null)
                _view.Celebrate($"Gate passed: {passed}");
        }

        private void AddWorkItems(IEnumerable<StudioRecord> records, string path)
        {
            foreach (StudioRecord record in records)
                _workItems[record.Id] = new WorkItem(record.Title, record.Status, path, record.Line);
        }

        private bool IsModuleOff(StudioDesk desk) =>
            desk.Module != null && (_snapshot == null || _snapshot.Profile(desk.Module) != "true");

        private void OpenButton(string relativePath, int line, string label)
        {
            if (!GUILayout.Button(new GUIContent(label, relativePath), EditorStyles.miniButton, GUILayout.Width(ButtonWidth)))
                return;

            string path = StudioPaths.ToAbsolute(_repositoryRoot, relativePath);

            if (!InternalEditorUtility.OpenFileAtLineExternal(path, Mathf.Max(1, line)))
                EditorUtility.OpenWithDefaultApp(path);
        }

        private void BuildStyles() =>
            _wrapped ??= new GUIStyle(EditorStyles.label) { wordWrap = true, richText = false };

        private string Ago(DateTime time)
        {
            TimeSpan span = _now - time;

            if (span.TotalSeconds < 5)
                return "just now";

            if (span.TotalMinutes < 1)
                return $"{(int)span.TotalSeconds} s ago";

            return span.TotalHours < 1 ? $"{(int)span.TotalMinutes} min ago" : $"{(int)span.TotalHours} h ago";
        }

        private static string StateLabel(LiveAgentState state) =>
            state == LiveAgentState.Waiting ? "Waiting for you" : state == LiveAgentState.Working ? "Working" : "Idle";

        private static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);
        #endregion

        #region Nested
        private readonly struct WorkItem
        {
            public readonly string Title;
            public readonly string Status;
            public readonly string Path;
            public readonly int Line;

            public WorkItem(string title, string status, string path, int line)
            {
                Title = title;
                Status = status;
                Path = path;
                Line = line;
            }
        }
        #endregion
    }
}
