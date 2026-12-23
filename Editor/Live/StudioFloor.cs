using System;
using System.Collections.Generic;
using System.Linq;

namespace GameStudioKit.Editor.Live
{
    /// <summary>
    /// Who is in the studio and what they do, built from live events. Hooks run in the background, so events can
    /// arrive slightly out of order: a late tool event never wakes an agent that has handed back or a session
    /// that has ended, and never hides a fresh permission prompt.
    /// </summary>
    public sealed class StudioFloor
    {
        #region Constants
        /// <summary>Name shown for a Claude Code session started without <c>--agent</c>.</summary>
        public const string MainSessionName = "main session";
        private const int FeedLimit = 200;
        private const string SessionStart = "SessionStart";
        private const string UserPromptSubmit = "UserPromptSubmit";
        private const string PreToolUse = "PreToolUse";
        private const string SubagentStart = "SubagentStart";
        #endregion

        #region StaticReadonlyFields
        /// <summary>A working agent counts as idle when its whole session has been silent for this long.</summary>
        public static readonly TimeSpan WorkingTimeout = TimeSpan.FromMinutes(30);
        /// <summary>An open prompt, or an idle session, is forgotten after this long.</summary>
        public static readonly TimeSpan SessionTimeout = TimeSpan.FromHours(8);
        private static readonly TimeSpan OutOfOrderWindow = TimeSpan.FromSeconds(1.5);
        private static readonly TimeSpan DelegationTimeout = TimeSpan.FromMinutes(10);
        #endregion

        #region ReadonlyFields
        private readonly Dictionary<string, Session> _sessions = new Dictionary<string, Session>(StringComparer.Ordinal);
        private readonly HashSet<string> _ended = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<LiveFeedEntry> _feed = new List<LiveFeedEntry>();
        private readonly List<LiveHandoff> _handoffs = new List<LiveHandoff>();
        #endregion

        #region Getters
        /// <summary>Every agent instance of the open sessions, finished subagents included.</summary>
        public IEnumerable<LiveAgent> Agents => _sessions.Values.SelectMany(session => session.Agents.Values);
        /// <summary>Latest events, oldest first.</summary>
        public IReadOnlyList<LiveFeedEntry> Feed => _feed;
        #endregion

        #region Executes
        /// <summary>Applies one event.</summary>
        public void Apply(LiveEvent liveEvent)
        {
            if (_ended.Contains(liveEvent.Session))
            {
                if (liveEvent.Name != SessionStart && liveEvent.Name != UserPromptSubmit)
                    return;

                _ended.Remove(liveEvent.Session);
            }

            if (!_sessions.TryGetValue(liveEvent.Session, out Session session))
            {
                session = new Session();
                _sessions.Add(liveEvent.Session, session);
            }

            if (liveEvent.Time > session.LastEvent)
                session.LastEvent = liveEvent.Time;

            if (liveEvent.Name == "SessionEnd")
            {
                string name = session.Agents.TryGetValue(string.Empty, out LiveAgent main) ? main.Name : NameOf(liveEvent);
                Log(liveEvent, name, "Left the studio (session ended)", LiveAgentState.Idle);
                _sessions.Remove(liveEvent.Session);
                _ended.Add(liveEvent.Session);

                return;
            }

            LiveAgent agent = FindOrAdd(session, liveEvent);

            if (agent == null || (agent.Finished && liveEvent.Name != SubagentStart))
                return;

            if (liveEvent.Time > agent.LastEvent)
                agent.LastEvent = liveEvent.Time;

            ApplyTo(session, agent, liveEvent);
        }

        /// <summary>State of <paramref name="agent"/> at <paramref name="now"/> (UTC), ageing agents whose session went silent.</summary>
        public LiveAgentState StateOf(LiveAgent agent, DateTime now)
        {
            TimeSpan silence = SilenceOf(agent, now);

            switch (agent.State)
            {
                case LiveAgentState.Working when silence > WorkingTimeout:
                case LiveAgentState.Waiting when silence > SessionTimeout:
                    return LiveAgentState.Idle;
                default:
                    return agent.State;
            }
        }

        /// <summary>
        /// Instances shown at the desk of <paramref name="name"/>, most urgent and most recent first. Sessions
        /// silent for longer than <see cref="SessionTimeout"/> are left out.
        /// </summary>
        public List<LiveAgent> At(string name, DateTime now) =>
            Agents.Where(agent => agent.Name == name && SilenceOf(agent, now) <= SessionTimeout)
                .OrderByDescending(agent => StateOf(agent, now)).ThenByDescending(agent => agent.LastEvent).ToList();

        /// <summary>Names of the present agents without a desk: plain sessions, built-in agents and other packages' agents.</summary>
        public List<string> Guests(DateTime now) =>
            Agents.Where(agent => !agent.Finished && !StudioRoster.Contains(agent.Name) && SilenceOf(agent, now) <= SessionTimeout)
                .Select(agent => agent.Name).Distinct().OrderBy(name => name, StringComparer.Ordinal).ToList();

        /// <summary>Agents stopped until the Head of Studio answers, longest wait first.</summary>
        public List<LiveAgent> Waiting(DateTime now) =>
            Agents.Where(agent => StateOf(agent, now) == LiveAgentState.Waiting).OrderBy(agent => agent.WaitingSince).ToList();
        #endregion

        #region Handoffs
        /// <summary>Work handed over since the last call, oldest first.</summary>
        public List<LiveHandoff> TakeHandoffs()
        {
            List<LiveHandoff> taken = new List<LiveHandoff>(_handoffs);
            _handoffs.Clear();

            return taken;
        }
        #endregion

        #region Utilities
        private void ApplyTo(Session session, LiveAgent agent, LiveEvent liveEvent)
        {
            switch (liveEvent.Name)
            {
                case SessionStart:
                    if (agent.Activity.Length == 0)
                    {
                        Set(agent, LiveAgentState.Idle, "Ready for your message");
                        Log(liveEvent, agent.Name, "Entered the studio (session started)", agent.State);
                    }

                    break;
                case UserPromptSubmit:
                    Set(agent, LiveAgentState.Working, "Thinking");
                    Log(liveEvent, agent.Name, "Started a turn", agent.State);
                    break;
                case PreToolUse:
                    ApplyToolStart(session, agent, liveEvent);
                    break;
                case "PermissionRequest":
                    Wait(agent, liveEvent, liveEvent.Tool == "AskUserQuestion"
                        ? "Asked you a question"
                        : "Needs your permission: " + Describe(liveEvent));
                    break;
                case "PostToolUse":
                case "PostToolUseFailure":
                case "PermissionDenied":
                    bool isAnswered = agent.State == LiveAgentState.Waiting && agent.WaitingTool == liveEvent.Tool &&
                        liveEvent.Time >= agent.WaitingSince;
                    bool isFirstSeen = agent.Activity.Length == 0;

                    if (isAnswered || isFirstSeen)
                        Set(agent, LiveAgentState.Working, "Thinking");

                    break;
                case SubagentStart:
                    agent.Finished = false;
                    agent.Started = liveEvent.Time;
                    Set(agent, LiveAgentState.Working, "Reading the brief");
                    AssignPending(session, agent, liveEvent.Time);
                    Log(liveEvent, agent.Name, "Started work", agent.State);
                    break;
                case "SubagentStop":
                    agent.Finished = true;
                    Set(agent, LiveAgentState.Idle, "Handed back");
                    Log(liveEvent, agent.Name, "Handed back", agent.State);

                    if (agent.DelegatedBy.Length > 0)
                        HandOver(liveEvent.Time, agent.Name, agent.DelegatedBy);

                    break;
                case "Stop":
                    Set(agent, LiveAgentState.Idle, "Finished its turn, your move");
                    Log(liveEvent, agent.Name, "Finished its turn", agent.State);
                    break;
                case "StopFailure":
                    Set(agent, LiveAgentState.Idle, "Stopped by an API error");
                    Log(liveEvent, agent.Name, agent.Activity, agent.State);
                    break;
                case "Interrupt":
                    // Subagents that really go on (background work) wake up again with their next event.
                    foreach (LiveAgent member in session.Agents.Values.Where(member => member.State != LiveAgentState.Idle))
                        Set(member, LiveAgentState.Idle, "Interrupted");

                    Log(liveEvent, agent.Name, "Interrupted", LiveAgentState.Idle);
                    break;
            }
        }

        private void ApplyToolStart(Session session, LiveAgent agent, LiveEvent liveEvent)
        {
            string activity = Describe(liveEvent);

            if (liveEvent.Tool == "AskUserQuestion")
            {
                Wait(agent, liveEvent, "Asked you a question");

                return;
            }

            if (liveEvent.Target.Length > 0)
                Delegate(session, agent, liveEvent);

            Log(liveEvent, agent.Name, activity, LiveAgentState.Working);

            if (agent.State == LiveAgentState.Waiting && liveEvent.Time - agent.WaitingSince < OutOfOrderWindow)
                return;

            Set(agent, LiveAgentState.Working, activity);
        }

        private void Wait(LiveAgent agent, LiveEvent liveEvent, string activity)
        {
            bool isRepeat = agent.State == LiveAgentState.Waiting && agent.Activity == activity;
            Set(agent, LiveAgentState.Waiting, activity);
            agent.WaitingTool = liveEvent.Tool;

            if (isRepeat)
                return;

            agent.WaitingSince = liveEvent.Time;
            Log(liveEvent, agent.Name, activity, agent.State);
        }

        private void Delegate(Session session, LiveAgent parent, LiveEvent liveEvent)
        {
            Delegation delegation = new Delegation(liveEvent.Target, parent.Name, liveEvent.Detail, liveEvent.Ids, liveEvent.Time);
            LiveAgent early = session.Agents.Values.FirstOrDefault(agent => agent.Name == liveEvent.Target && !agent.IsMain &&
                !agent.Assigned && (agent.Started - liveEvent.Time).Duration() < OutOfOrderWindow);

            if (early != null)
                Assign(early, delegation, liveEvent.Time);
            else
                session.Pending.Add(delegation);
        }

        private void AssignPending(Session session, LiveAgent agent, DateTime time)
        {
            session.Pending.RemoveAll(delegation => time - delegation.Time > DelegationTimeout);

            if (agent.Assigned)
                return;

            int index = session.Pending.FindIndex(delegation => delegation.Target == agent.Name);

            if (index < 0)
                return;

            Assign(agent, session.Pending[index], time);
            session.Pending.RemoveAt(index);
        }

        private void Assign(LiveAgent agent, Delegation delegation, DateTime time)
        {
            agent.Assigned = true;
            agent.DelegatedBy = delegation.By;
            agent.Assignment = delegation.Description;
            agent.Ids = delegation.Ids;
            HandOver(time, delegation.By, agent.Name);
        }

        private void HandOver(DateTime time, string from, string to)
        {
            if (from == to)
                return;

            _handoffs.Add(new LiveHandoff(time, from, to));

            if (_handoffs.Count > FeedLimit)
                _handoffs.RemoveAt(0);
        }

        private static LiveAgent FindOrAdd(Session session, LiveEvent liveEvent)
        {
            if (session.Agents.TryGetValue(liveEvent.AgentId, out LiveAgent agent))
            {
                if (agent.IsMain && liveEvent.AgentType.Length > 0)
                    agent.Name = liveEvent.AgentType;

                return agent;
            }

            // Claude Code's internal helpers also raise SubagentStop, without a start.
            if (liveEvent.Name == "SubagentStop" || (liveEvent.AgentId.Length > 0 && liveEvent.AgentType.Length == 0))
                return null;

            agent = new LiveAgent(liveEvent.Session, liveEvent.AgentId, NameOf(liveEvent)) { Started = liveEvent.Time };
            session.Agents.Add(liveEvent.AgentId, agent);

            return agent;
        }

        private static void Set(LiveAgent agent, LiveAgentState state, string activity)
        {
            agent.State = state;
            agent.Activity = activity;
        }

        private void Log(LiveEvent liveEvent, string agent, string text, LiveAgentState state)
        {
            _feed.Add(new LiveFeedEntry(liveEvent.Time, agent, text, state));

            if (_feed.Count > FeedLimit)
                _feed.RemoveRange(0, _feed.Count - FeedLimit);
        }

        private TimeSpan SilenceOf(LiveAgent agent, DateTime now) =>
            _sessions.TryGetValue(agent.Session, out Session session) ? now - session.LastEvent : TimeSpan.MaxValue;

        private static string NameOf(LiveEvent liveEvent) =>
            liveEvent.AgentType.Length > 0 ? liveEvent.AgentType : MainSessionName;

        private static string Describe(LiveEvent liveEvent)
        {
            switch (liveEvent.Tool)
            {
                case "Write":
                case "Edit":
                case "MultiEdit":
                case "NotebookEdit":
                    return With("Editing", liveEvent.Detail);
                case "Read":
                    return With("Reading", liveEvent.Detail);
                case "Grep":
                case "Glob":
                    return "Searching the project";
                case "Bash":
                case "PowerShell":
                    return liveEvent.Detail.Length > 0 ? "Running: " + liveEvent.Detail : "Running a command";
                case "WebSearch":
                case "WebFetch":
                    return "Researching on the web";
                case "Skill":
                    return liveEvent.Detail.Length > 0 ? "Using /" + liveEvent.Detail : "Using a skill";
                case "Agent":
                case "Task":
                    return With(liveEvent.Target.Length > 0 ? "Delegating to " + liveEvent.Target + ":" : "Delegating:", liveEvent.Detail).TrimEnd(':');
                default:
                    return liveEvent.Tool.Length > 0 ? "Using " + liveEvent.Tool : "Working";
            }
        }

        private static string With(string verb, string detail) => detail.Length > 0 ? verb + " " + detail : verb;
        #endregion

        #region Nested
        private sealed class Session
        {
            public readonly Dictionary<string, LiveAgent> Agents = new Dictionary<string, LiveAgent>(StringComparer.Ordinal);
            public readonly List<Delegation> Pending = new List<Delegation>();
            public DateTime LastEvent;
        }

        private sealed class Delegation
        {
            public readonly string Target;
            public readonly string By;
            public readonly string Description;
            public readonly IReadOnlyList<string> Ids;
            public readonly DateTime Time;

            public Delegation(string target, string by, string description, IReadOnlyList<string> ids, DateTime time)
            {
                Target = target;
                By = by;
                Description = description;
                Ids = ids;
                Time = time;
            }
        }
        #endregion
    }
}
