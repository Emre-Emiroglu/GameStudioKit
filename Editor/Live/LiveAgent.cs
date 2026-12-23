using System;
using System.Collections.Generic;

namespace GameStudioKit.Editor.Live
{
    /// <summary>
    /// What an agent is doing, from least to most urgent.
    /// </summary>
    public enum LiveAgentState
    {
        /// <summary>Not running, or its turn is over.</summary>
        Idle,
        /// <summary>In the middle of a turn.</summary>
        Working,
        /// <summary>Stopped until the Head of Studio answers a permission prompt or a question.</summary>
        Waiting
    }

    /// <summary>
    /// One running (or finished) instance of an agent: a main session or a subagent. Two instances of the same
    /// agent share a desk.
    /// </summary>
    public sealed class LiveAgent
    {
        #region ReadonlyFields
        private readonly string _session;
        private readonly string _id;
        #endregion

        #region Fields
        private string _name;
        private IReadOnlyList<string> _ids = Array.Empty<string>();
        #endregion

        #region Getters
        /// <summary>Claude Code session the agent runs in.</summary>
        public string Session => _session;
        /// <summary>Subagent instance; empty for the main session.</summary>
        public string Id => _id;
        /// <summary>True for the session the Head of Studio talks to.</summary>
        public bool IsMain => _id.Length == 0;
        /// <summary>Agent name; <see cref="StudioFloor.MainSessionName"/> for a session without an agent.</summary>
        public string Name { get => _name; internal set => _name = value; }
        /// <summary>State after the last event. <see cref="StudioFloor.StateOf"/> also ages it.</summary>
        public LiveAgentState State { get; internal set; }
        /// <summary>What it does or did last.</summary>
        public string Activity { get; internal set; } = string.Empty;
        /// <summary>Time of its last event (UTC).</summary>
        public DateTime LastEvent { get; internal set; }
        /// <summary>A subagent that has handed back.</summary>
        public bool Finished { get; internal set; }
        /// <summary>Agent that delegated the work; empty when unknown.</summary>
        public string DelegatedBy { get; internal set; } = string.Empty;
        /// <summary>Short description of the delegated work; empty when unknown.</summary>
        public string Assignment { get; internal set; } = string.Empty;
        /// <summary>ID-like words from the brief, in order.</summary>
        public IReadOnlyList<string> Ids { get => _ids; internal set => _ids = value; }
        internal DateTime Started { get; set; }
        internal bool Assigned { get; set; }
        internal string WaitingTool { get; set; } = string.Empty;
        internal DateTime WaitingSince { get; set; }
        #endregion

        #region Constructor
        internal LiveAgent(string session, string id, string name)
        {
            _session = session;
            _id = id;
            _name = name;
        }
        #endregion
    }

    /// <summary>
    /// Work going from one agent to another: a brief on its way to a specialist, or the result on its way back.
    /// </summary>
    public readonly struct LiveHandoff
    {
        #region ReadonlyFields
        private readonly DateTime _time;
        private readonly string _from;
        private readonly string _to;
        #endregion

        #region Getters
        /// <summary>When it happened (UTC).</summary>
        public DateTime Time => _time;
        /// <summary>Agent that hands over.</summary>
        public string From => _from;
        /// <summary>Agent that receives.</summary>
        public string To => _to;
        #endregion

        #region Constructor
        public LiveHandoff(DateTime time, string from, string to)
        {
            _time = time;
            _from = from;
            _to = to;
        }
        #endregion
    }

    /// <summary>
    /// One line of the event feed.
    /// </summary>
    public readonly struct LiveFeedEntry
    {
        #region ReadonlyFields
        private readonly DateTime _time;
        private readonly string _agent;
        private readonly string _text;
        private readonly LiveAgentState _state;
        #endregion

        #region Getters
        /// <summary>When it happened (UTC).</summary>
        public DateTime Time => _time;
        /// <summary>Agent it is about.</summary>
        public string Agent => _agent;
        /// <summary>What happened.</summary>
        public string Text => _text;
        /// <summary>State of the agent after the event.</summary>
        public LiveAgentState State => _state;
        #endregion

        #region Constructor
        public LiveFeedEntry(DateTime time, string agent, string text, LiveAgentState state)
        {
            _time = time;
            _agent = agent;
            _text = text;
            _state = state;
        }
        #endregion
    }
}
