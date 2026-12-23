using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using GameStudioKit.Editor.Installation;

namespace GameStudioKit.Editor.Live
{
    /// <summary>
    /// Exchanges messages with a running Claude Code session through files in the live folder. A message waits in
    /// the session's inbox until the <c>listen</c> hook, which runs between turns, takes it and wakes the session;
    /// replies come back in <c>chat.jsonl</c>. Works only while <see cref="IsEnabled"/> is on.
    /// </summary>
    public sealed class StudioChat
    {
        #region Constants
        /// <summary>Sender name of the Head of Studio in the chat log.</summary>
        public const string You = "you";
        private const string SwitchFile = "chat.on";
        private const string LogFile = "chat.jsonl";
        private const string InboxFolder = "inbox";
        private const string ListenersFolder = "listen";
        private const string IgnoreFile = ".gitignore";
        #endregion

        #region ReadonlyFields
        private readonly string _folder;
        private readonly List<ChatMessage> _messages = new List<ChatMessage>();
        #endregion

        #region Fields
        private DateTime _logTime;
        private long _logLength = -1;
        #endregion

        #region Getters
        /// <summary>Delivered messages and replies, oldest first.</summary>
        public IReadOnlyList<ChatMessage> Messages => _messages;
        /// <summary>The chat is switched on in this repository, on this computer.</summary>
        public bool IsEnabled => File.Exists(Path.Combine(_folder, SwitchFile));
        #endregion

        #region Constructor
        public StudioChat(string repositoryRoot) => _folder = StudioPaths.ToAbsolute(repositoryRoot, LiveEventLog.FolderPath);
        #endregion

        #region Executes
        /// <summary>Switches the chat on or off. Off also drops messages that were not delivered.</summary>
        public void SetEnabled(bool isEnabled)
        {
            string path = Path.Combine(_folder, SwitchFile);

            if (isEnabled)
            {
                Directory.CreateDirectory(_folder);
                string ignore = Path.Combine(_folder, IgnoreFile);

                if (!File.Exists(ignore))
                    File.WriteAllText(ignore, "*\n");

                File.WriteAllText(path, string.Empty);

                return;
            }

            File.Delete(path);
            string inbox = Path.Combine(_folder, InboxFolder);

            if (Directory.Exists(inbox))
                Directory.Delete(inbox, true);
        }

        /// <summary>Puts a message into the inbox of <paramref name="session"/>; <paramref name="target"/> is the desk it is about, or empty.</summary>
        public void Send(string session, string target, string text)
        {
            string inbox = InboxOf(session);
            Directory.CreateDirectory(inbox);

            JsonObject message = new JsonObject();
            message.Set("to", target ?? string.Empty);
            message.Set("text", text.Trim());

            // Renamed when complete, so the hook never reads half a message.
            string path = Path.Combine(inbox, DateTime.UtcNow.Ticks.ToString("D19", CultureInfo.InvariantCulture) + ".json");
            File.WriteAllText(path + ".tmp", SimpleJson.Serialize(message));
            File.Move(path + ".tmp", path);
        }

        /// <summary>Number of messages that wait for <paramref name="session"/> to take them.</summary>
        public int PendingCount(string session)
        {
            string inbox = InboxOf(session);

            return Directory.Exists(inbox) ? Directory.GetFiles(inbox, "*.json").Length : 0;
        }

        /// <summary>True when <paramref name="session"/> is between turns and takes a message at once.</summary>
        public bool IsListening(string session)
        {
            string path = Path.Combine(_folder, ListenersFolder, session);

            try
            {
                return File.Exists(path) && int.TryParse(File.ReadLines(path).FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out int id) &&
                    IsPython(id);
            }
            catch (IOException)
            {
                return false;
            }
        }

        /// <summary>Reads the chat log again when it changed; true when it did.</summary>
        public bool Refresh()
        {
            FileInfo file = new FileInfo(Path.Combine(_folder, LogFile));

            if (!file.Exists || (file.Length == _logLength && file.LastWriteTimeUtc == _logTime))
                return false;

            _logLength = file.Length;
            _logTime = file.LastWriteTimeUtc;
            string text;

            using (FileStream stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (StreamReader reader = new StreamReader(stream))
                text = reader.ReadToEnd();

            _messages.Clear();

            foreach (string line in text.Split('\n'))
            {
                if (ChatMessage.TryParse(line, out ChatMessage message))
                    _messages.Add(message);
            }

            return true;
        }
        #endregion

        #region Utilities
        private string InboxOf(string session) => Path.Combine(_folder, InboxFolder, session);

        // The process id may belong to another program once the listener is gone.
        private static bool IsPython(int id)
        {
            try
            {
                using Process process = Process.GetProcessById(id);

                return process.ProcessName.IndexOf("py", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException)
            {
                return false;
            }
        }
        #endregion
    }

    /// <summary>
    /// One line of the chat log.
    /// </summary>
    public sealed class ChatMessage
    {
        #region ReadonlyFields
        private readonly DateTime _time;
        private readonly string _session;
        private readonly string _sender;
        private readonly string _target;
        private readonly string _text;
        #endregion

        #region Getters
        /// <summary>When it was delivered or answered (UTC).</summary>
        public DateTime Time => _time;
        /// <summary>Claude Code session.</summary>
        public string Session => _session;
        /// <summary><see cref="StudioChat.You"/> or the agent the session runs as.</summary>
        public string Sender => _sender;
        /// <summary>Desk the message is about; may be empty.</summary>
        public string Target => _target;
        /// <summary>Full text.</summary>
        public string Text => _text;
        #endregion

        #region Constructor
        private ChatMessage(DateTime time, string session, string sender, string target, string text)
        {
            _time = time;
            _session = session;
            _sender = sender;
            _target = target;
            _text = text;
        }
        #endregion

        #region Executes
        /// <summary>Reads one log line; false when it is not a message.</summary>
        public static bool TryParse(string line, out ChatMessage message)
        {
            message = null;

            if (string.IsNullOrWhiteSpace(line))
                return false;

            try
            {
                if (!(SimpleJson.Parse(line) is JsonObject data) || !data.TryGet("t", out object time) || !(time is JsonNumber number) ||
                    !long.TryParse(number.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long milliseconds))
                    return false;

                string text = Read(data, "text");

                if (text.Length == 0)
                    return false;

                message = new ChatMessage(DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime, Read(data, "s"), Read(data, "from"),
                    Read(data, "to"), text);

                return true;
            }
            catch (Exception exception) when (exception is FormatException || exception is ArgumentOutOfRangeException)
            {
                return false;
            }
        }
        #endregion

        #region Utilities
        private static string Read(JsonObject data, string key) =>
            data.TryGet(key, out object value) && value is string text ? text : string.Empty;
        #endregion
    }
}
