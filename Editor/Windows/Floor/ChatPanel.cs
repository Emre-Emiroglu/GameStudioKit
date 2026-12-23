using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameStudioKit.Editor.Live;
using UnityEditor;
using UnityEngine;

namespace GameStudioKit.Editor.Windows.Floor
{
    /// <summary>
    /// The chat tab of the Studio Floor: writes to a running Claude Code session and shows its replies. Without a
    /// connected session the message can still be copied and pasted into Claude Code.
    /// </summary>
    public sealed class ChatPanel
    {
        #region Constants
        private const string Producer = "producer";
        private const string DraftControl = "GameStudioKit.StudioFloor.Draft";
        private const float ButtonWidth = 64f;
        private const float DraftHeight = 48f;
        private const int ShownMessages = 40;
        private const string OffMessage = "Write to your running Claude Code session from here. While it is on, the conversation, also what you type in Claude Code, is kept in .claude/gamestudiokit/live on this computer (ignored by git). Permissions are still asked in Claude Code.";
        private const string NoSessionMessage = "No Claude Code session in this folder yet.";
        private const string ConnectedMessage = "Connected: takes your message at once.";
        private const string BusyMessage = "Busy: takes your message when its turn ends.";
        private const string SilentMessage = "Not listening yet: write once in Claude Code, it listens after each turn from then on.";
        #endregion

        #region ReadonlyFields
        private readonly StudioChat _chat;
        private readonly List<LiveAgent> _sessions = new List<LiveAgent>();
        #endregion

        #region Fields
        private bool _isEnabled;
        private bool _isListening;
        private bool _isBusy;
        private int _pending;
        private string _session = string.Empty;
        private Vector2 _scroll;
        private GUIStyle _text;
        private GUIStyle _draftStyle;
        #endregion

        #region Getters
        /// <summary>Text being written; kept by the window across domain reloads.</summary>
        public string Draft { get; set; } = string.Empty;
        #endregion

        #region Constructor
        public ChatPanel(string repositoryRoot) => _chat = new StudioChat(repositoryRoot);
        #endregion

        #region Executes
        /// <summary>Reads the connection state and new messages; call it outside <c>OnGUI</c>.</summary>
        public void Poll(StudioFloor floor, DateTime now)
        {
            _isEnabled = _chat.IsEnabled;
            _sessions.Clear();
            _sessions.AddRange(floor.Agents.Where(agent => agent.IsMain && now - agent.LastEvent <= StudioFloor.SessionTimeout)
                .OrderByDescending(agent => agent.Name == Producer).ThenByDescending(agent => agent.LastEvent));

            if (_sessions.All(agent => agent.Session != _session))
                _session = _sessions.Count > 0 ? _sessions[0].Session : string.Empty;

            LiveAgent current = _sessions.FirstOrDefault(agent => agent.Session == _session);
            _isBusy = current != null && floor.StateOf(current, now) != LiveAgentState.Idle;
            _isListening = _isEnabled && current != null && _chat.IsListening(_session);
            _pending = _isEnabled && current != null ? _chat.PendingCount(_session) : 0;

            if (_isEnabled && _chat.Refresh())
                _scroll.y = float.MaxValue;
        }

        /// <summary>Text for the clipboard: the message with the desk it is about.</summary>
        public static string Compose(string target, string text) =>
            string.IsNullOrEmpty(target) ? text.Trim() : $"For {target}: {text.Trim()}";

        /// <summary>Draws the tab. <paramref name="selected"/> is the selected desk; returns a notice to show, or null.</summary>
        public string Draw(string selected)
        {
            _text ??= new GUIStyle(EditorStyles.label) { wordWrap = true, richText = false };
            _draftStyle ??= new GUIStyle(EditorStyles.textArea) { wordWrap = true };

            LiveAgent current = _sessions.FirstOrDefault(agent => agent.Session == _session);
            // The desk of the session itself needs no address, nor does a guest who has no desk.
            string target = StudioRoster.Contains(selected) && selected != current?.Name ? selected : string.Empty;

            DrawConnection();
            DrawMessages();

            return DrawDraft(target);
        }
        #endregion

        #region Drawing
        private void DrawConnection()
        {
            if (!_isEnabled)
            {
                GUILayout.Label(OffMessage, _text);

                if (GUILayout.Button("Turn on chat"))
                    Switch(true);

                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                string state = _sessions.Count == 0 ? NoSessionMessage : _isListening ? ConnectedMessage : _isBusy ? BusyMessage : SilentMessage;
                GUILayout.Label(_pending > 0 ? $"{state} {_pending} waiting." : state, EditorStyles.wordWrappedMiniLabel);

                if (GUILayout.Button(new GUIContent("Turn off", "Stops listening and drops messages that were not delivered"), EditorStyles.miniButton, GUILayout.Width(ButtonWidth)))
                    Switch(false);
            }

            if (_sessions.Count < 2)
                return;

            int index = _sessions.FindIndex(agent => agent.Session == _session);
            string[] names = _sessions.Select(agent => $"{agent.Name}, {agent.LastEvent.ToLocalTime():HH.mm} ({agent.Session.Substring(0, Math.Min(4, agent.Session.Length))})").ToArray();
            int next = EditorGUILayout.Popup(index, names);

            if (next >= 0 && next != index)
                _session = _sessions[next].Session;
        }

        private void DrawMessages()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));

            if (_isEnabled)
            {
                List<ChatMessage> messages = _chat.Messages.Where(message => message.Session == _session).ToList();

                foreach (ChatMessage message in messages.Skip(Math.Max(0, messages.Count - ShownMessages)))
                {
                    string about = message.Target.Length > 0 ? $" → {message.Target}" : string.Empty;
                    GUILayout.Label($"{message.Sender}{about} · {message.Time.ToLocalTime():HH:mm}", EditorStyles.miniBoldLabel);
                    GUILayout.Label(message.Text, _text);
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private string DrawDraft(string target)
        {
            string notice = null;
            GUI.SetNextControlName(DraftControl);
            Draft = EditorGUILayout.TextArea(Draft, _draftStyle, GUILayout.Height(DraftHeight));

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(target.Length > 0 ? $"About {target}" : "To the session", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                bool isEmpty = string.IsNullOrWhiteSpace(Draft);

                using (new EditorGUI.DisabledScope(isEmpty))
                {
                    if (GUILayout.Button(new GUIContent("Copy", "Copy the message to paste it into Claude Code"), EditorStyles.miniButton, GUILayout.Width(ButtonWidth)))
                    {
                        EditorGUIUtility.systemCopyBuffer = Compose(target, Draft);
                        notice = "Copied: paste it into Claude Code";
                    }
                }

                using (new EditorGUI.DisabledScope(isEmpty || !_isEnabled || _session.Length == 0))
                {
                    if (GUILayout.Button("Send", EditorStyles.miniButton, GUILayout.Width(ButtonWidth)))
                        notice = Send(target);
                }
            }

            return notice;
        }
        #endregion

        #region Utilities
        private string Send(string target)
        {
            try
            {
                _chat.Send(_session, target, Draft);
                Draft = string.Empty;
                _pending++;
                // A focused text area keeps showing its old text.
                GUI.FocusControl(null);

                return null;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return $"Not sent: {exception.Message}";
            }
        }

        private void Switch(bool isOn)
        {
            try
            {
                _chat.SetEnabled(isOn);
                _isEnabled = isOn;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning($"GameStudioKit: could not switch the chat: {exception.Message}");
            }

            // The controls changed in the middle of an event.
            GUIUtility.ExitGUI();
        }
        #endregion
    }
}
