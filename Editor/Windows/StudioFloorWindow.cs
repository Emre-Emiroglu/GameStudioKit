using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameStudioKit.Editor.Documents;
using GameStudioKit.Editor.Installation;
using GameStudioKit.Editor.Live;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace GameStudioKit.Editor.Windows
{
    /// <summary>
    /// Live floor plan of the studio (<c>Tools → GameStudioKit → Studio Floor</c>): one room per department, one desk
    /// per agent, who works, who waits for the Head of Studio, and the latest events. Read-only: it shows what the
    /// <c>live-event</c> hook logs and never talks to Claude Code.
    /// </summary>
    public sealed class StudioFloorWindow : EditorWindow
    {
        #region Constants
        private const string MenuItem = "Tools/GameStudioKit/Studio Floor";
        private const string SetupMenuItem = "Tools/GameStudioKit/Studio Setup";
        private const string DashboardMenuItem = "Tools/GameStudioKit/Studio Dashboard";
        private const string Name = "Studio Floor";
        private const string LiveCommand = "studio_hooks.py\\\" live-event";
        private const string GuestsRoom = "Guests";
        private const float MinWidth = 420f;
        private const float MinHeight = 420f;
        private const float RoomWidth = 260f;
        private const float DeskWidth = 80f;
        private const float DeskHeight = 70f;
        private const float AvatarSize = 34f;
        private const float RoomHeader = 22f;
        private const float Gap = 6f;
        private const float PanelHeight = 200f;
        private const float ButtonWidth = 80f;
        private const double PollSeconds = 0.5;
        private const double DocumentSeconds = 10;
        private const int MaxColumns = 4;
        private const string NotRegisteredMessage = "Live events are not registered in .claude/settings.json, so the floor stays empty. Open Studio Setup, keep \"Register studio hooks\" on, install, then restart Claude Code.";
        private const string NoEventsMessage = "No live events yet. Start Claude Code in the repository root ('claude --agent producer'); the hooks need Python 3 on the PATH.";
        #endregion

        #region StaticReadonlyFields
        private static readonly Color WorkingColor = new Color(0.16f, 0.47f, 0.80f);
        private static readonly Color WaitingColor = new Color(0.98f, 0.72f, 0.16f);
        #endregion

        #region Fields
        [SerializeField] private string _selected = "producer";
        private string _repositoryRoot;
        private string _unityProjectRoot;
        private LiveEventLog _log;
        private StudioFloor _floor;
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
        private GUIStyle _deskLabel;
        private GUIStyle _initials;
        private GUIStyle _badge;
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
            _now = DateTime.UtcNow;
            ReadDocuments();
            Poll();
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
                return;

            _nextPoll = time + PollSeconds;

            if (time >= _nextDocuments)
            {
                _nextDocuments = time + DocumentSeconds;
                ReadDocuments();
            }

            Poll();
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
            DrawRooms();
            EditorGUILayout.EndScrollView();

            using (new EditorGUILayout.HorizontalScope(GUILayout.Height(PanelHeight)))
            {
                float half = Mathf.Floor(position.width * 0.5f) - Gap;
                DrawDetail(half);
                DrawFeed(half);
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

        private void DrawRooms()
        {
            List<StudioDepartment> rooms = StudioRoster.Departments.ToList();
            List<string> guests = _floor.Guests(_now);

            if (guests.Count > 0)
                rooms.Add(new StudioDepartment(GuestsRoom, guests.Select(guest => new StudioDesk(guest)).ToArray()));

            // Room for the vertical scroll bar, so its appearance does not change the layout.
            float width = position.width - 20f;
            int columns = Mathf.Clamp(Mathf.FloorToInt((width - Gap) / (RoomWidth + Gap)), 1, MaxColumns);
            float roomWidth = Mathf.Floor((width - Gap * (columns + 1)) / columns);
            int desksPerRow = Mathf.Max(1, Mathf.FloorToInt((roomWidth - Gap) / DeskWidth));

            for (int first = 0; first < rooms.Count; first += columns)
            {
                List<StudioDepartment> row = rooms.Skip(first).Take(columns).ToList();
                int deskRows = row.Max(room => Mathf.CeilToInt(room.Desks.Count / (float)desksPerRow));
                float height = RoomHeader + deskRows * DeskHeight + Gap;
                Rect rect = GUILayoutUtility.GetRect(width, height + Gap);

                for (int index = 0; index < row.Count; index++)
                    DrawRoom(new Rect(rect.x + Gap + index * (roomWidth + Gap), rect.y + Gap, roomWidth, height), row[index], desksPerRow);
            }
        }

        private void DrawRoom(Rect rect, StudioDepartment room, int desksPerRow)
        {
            GUI.Box(rect, GUIContent.none, EditorStyles.helpBox);
            GUI.Label(new Rect(rect.x + Gap, rect.y + 3f, rect.width - Gap * 2f, 18f), room.Name, EditorStyles.boldLabel);

            float deskWidth = (rect.width - Gap) / desksPerRow;

            for (int index = 0; index < room.Desks.Count; index++)
            {
                Rect desk = new Rect(rect.x + Gap * 0.5f + index % desksPerRow * deskWidth,
                    rect.y + RoomHeader + index / desksPerRow * DeskHeight, deskWidth, DeskHeight);
                DrawDesk(desk, room.Desks[index]);
            }
        }

        private void DrawDesk(Rect rect, StudioDesk desk)
        {
            List<LiveAgent> present = _floor.At(desk.Agent, _now);
            LiveAgent agent = present.FirstOrDefault();
            LiveAgentState state = agent == null ? LiveAgentState.Idle : _floor.StateOf(agent, _now);
            int active = present.Count(instance => _floor.StateOf(instance, _now) != LiveAgentState.Idle);
            bool isOff = agent == null && IsModuleOff(desk);

            if (desk.Agent == _selected)
                EditorGUI.DrawRect(new Rect(rect.x + 1f, rect.y, rect.width - 2f, rect.height - 2f), WithAlpha(WorkingColor, 0.22f));

            Color previous = GUI.color;

            if (isOff)
                GUI.color = WithAlpha(previous, 0.4f);

            Rect avatar = new Rect(Mathf.Round(rect.center.x - AvatarSize * 0.5f), rect.y + 4f, AvatarSize, AvatarSize);
            EditorGUI.DrawRect(avatar, AvatarColor(state));
            _initials.normal.textColor = state == LiveAgentState.Waiting ? Color.black : state == LiveAgentState.Working ? Color.white : EditorStyles.label.normal.textColor;
            GUI.Label(avatar, Initials(desk.Agent), _initials);
            GUI.Label(new Rect(rect.x, avatar.yMax + 1f, rect.width, 28f), desk.Agent.Replace('-', ' '), _deskLabel);
            GUI.color = previous;

            if (state != LiveAgentState.Idle)
            {
                Rect badge = new Rect(avatar.xMax - 7f, avatar.y - 3f, 20f, 14f);
                EditorGUI.DrawRect(badge, new Color(0.12f, 0.12f, 0.12f));
                GUI.Label(badge, state == LiveAgentState.Waiting ? "!" : WorkingDots(), _badge);
            }

            if (active > 1)
                GUI.Label(new Rect(avatar.xMax + 2f, avatar.yMax - 14f, 24f, 14f), $"×{active}", EditorStyles.miniLabel);

            string tooltip = isOff ? "Optional module, off in the Head of Studio profile" : agent == null ? "Not called yet" : agent.Activity;

            if (GUI.Button(rect, new GUIContent(string.Empty, $"{desk.Agent}\n{tooltip}"), GUIStyle.none))
                _selected = desk.Agent;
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

        private void DrawFeed(float width)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(width), GUILayout.ExpandHeight(true)))
            {
                GUILayout.Label("Latest events", EditorStyles.boldLabel);
                _feedScroll = EditorGUILayout.BeginScrollView(_feedScroll);

                for (int index = _floor.Feed.Count - 1; index >= 0; index--)
                {
                    LiveFeedEntry entry = _floor.Feed[index];
                    string mark = entry.State == LiveAgentState.Waiting ? "! " : string.Empty;
                    string text = $"{entry.Time.ToLocalTime():HH:mm:ss}  {mark}{entry.Agent}: {entry.Text}";

                    if (GUILayout.Button(new GUIContent(text, text), EditorStyles.miniLabel, GUILayout.MaxWidth(width - 30f)))
                        _selected = entry.Agent;
                }

                EditorGUILayout.EndScrollView();
            }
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
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // A document is being written: the next read, in a few seconds, gets it.
            }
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

        private void BuildStyles()
        {
            _wrapped ??= new GUIStyle(EditorStyles.label) { wordWrap = true, richText = false };
            _deskLabel ??= new GUIStyle(EditorStyles.miniLabel) { wordWrap = true, richText = false, alignment = TextAnchor.UpperCenter, padding = new RectOffset() };
            _initials ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, padding = new RectOffset() };

            if (_badge != null)
                return;

            _badge = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, padding = new RectOffset() };
            _badge.normal.textColor = Color.white;
        }

        private string Ago(DateTime time)
        {
            TimeSpan span = _now - time;

            if (span.TotalSeconds < 5)
                return "just now";

            if (span.TotalMinutes < 1)
                return $"{(int)span.TotalSeconds} s ago";

            return span.TotalHours < 1 ? $"{(int)span.TotalMinutes} min ago" : $"{(int)span.TotalHours} h ago";
        }

        private string WorkingDots() => new string('.', 1 + (int)(_now.Ticks / (TimeSpan.TicksPerSecond / 2) % 3));

        private static string StateLabel(LiveAgentState state) =>
            state == LiveAgentState.Waiting ? "Waiting for you" : state == LiveAgentState.Working ? "Working" : "Idle";

        private static string Initials(string agent)
        {
            string[] parts = agent.Split(new[] { '-', ' ' }, StringSplitOptions.RemoveEmptyEntries);

            return string.Concat(parts.Take(2).Select(part => part.Substring(0, part[0] == '2' || part[0] == '3' ? 2 : 1))).ToUpperInvariant();
        }

        private static Color AvatarColor(LiveAgentState state)
        {
            switch (state)
            {
                case LiveAgentState.Working:
                    return WorkingColor;
                case LiveAgentState.Waiting:
                    return WaitingColor;
                default:
                    return EditorGUIUtility.isProSkin ? new Color(0.33f, 0.33f, 0.33f) : new Color(0.70f, 0.70f, 0.70f);
            }
        }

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
