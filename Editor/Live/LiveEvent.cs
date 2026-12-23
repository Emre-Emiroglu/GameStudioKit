using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GameStudioKit.Editor.Installation;

namespace GameStudioKit.Editor.Live
{
    /// <summary>
    /// One line of the live log, written by the <c>live-event</c> command of <c>studio_hooks.py</c>.
    /// </summary>
    public sealed class LiveEvent
    {
        #region ReadonlyFields
        private readonly DateTime _time;
        private readonly string _name;
        private readonly string _session;
        private readonly string _agentId;
        private readonly string _agentType;
        private readonly string _tool;
        private readonly string _detail;
        private readonly string _target;
        private readonly string[] _ids;
        #endregion

        #region Getters
        /// <summary>When the hook ran (UTC).</summary>
        public DateTime Time => _time;
        /// <summary>Claude Code hook event name.</summary>
        public string Name => _name;
        /// <summary>Claude Code session.</summary>
        public string Session => _session;
        /// <summary>Subagent instance; empty for the main session.</summary>
        public string AgentId => _agentId;
        /// <summary>Agent name; empty for a main session started without an agent.</summary>
        public string AgentType => _agentType;
        /// <summary>Tool name for tool events; empty otherwise.</summary>
        public string Tool => _tool;
        /// <summary>File path, skill name or description of the tool call; may be empty.</summary>
        public string Detail => _detail;
        /// <summary>Agent a delegation goes to; empty otherwise.</summary>
        public string Target => _target;
        /// <summary>ID-like words (<c>CORE-03</c>) in a delegation brief. Not all of them are studio IDs.</summary>
        public IReadOnlyList<string> Ids => _ids;
        #endregion

        #region Constructor
        private LiveEvent(DateTime time, JsonObject data)
        {
            _time = time;
            _name = Text(data, "e");
            _session = Text(data, "s");
            _agentId = Text(data, "a");
            _agentType = Text(data, "n");
            _tool = Text(data, "tool");
            _detail = Text(data, "d");
            _target = Text(data, "to");
            _ids = data.TryGet("ids", out object ids) && ids is List<object> list
                ? list.OfType<string>().ToArray()
                : Array.Empty<string>();
        }
        #endregion

        #region Executes
        /// <summary>Reads one log line; false when it is not a usable event.</summary>
        public static bool TryParse(string line, out LiveEvent liveEvent)
        {
            liveEvent = null;

            if (string.IsNullOrWhiteSpace(line))
                return false;

            try
            {
                if (!(SimpleJson.Parse(line) is JsonObject data) || !data.TryGet("t", out object time) || !(time is JsonNumber number) ||
                    !long.TryParse(number.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long milliseconds))
                    return false;

                LiveEvent parsed = new LiveEvent(DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime, data);

                if (parsed._name.Length == 0 || parsed._session.Length == 0)
                    return false;

                liveEvent = parsed;

                return true;
            }
            catch (Exception exception) when (exception is FormatException || exception is ArgumentOutOfRangeException)
            {
                return false;
            }
        }
        #endregion

        #region Utilities
        private static string Text(JsonObject data, string key) =>
            data.TryGet(key, out object value) && value is string text ? text : string.Empty;
        #endregion
    }
}
