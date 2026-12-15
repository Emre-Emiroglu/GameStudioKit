using System;
using System.Collections.Generic;

namespace GameStudioKit.Editor.Installation
{
    /// <summary>
    /// Merges GameStudioKit's hook registrations (and, optionally, <c>"agent": "producer"</c>) into the text of
    /// <c>.claude/settings.json</c>. Hook handlers whose command contains <see cref="HookMarker"/> belong to
    /// GameStudioKit: they are removed and re-added from the shipped spec on every install; everything else in
    /// the file is kept. The <c>agent</c> key is added only when the option is on and no agent is set, and
    /// removed only when GameStudioKit added it. <c>Installer~/install-studio.sh</c> implements the same rules.
    /// </summary>
    public static class SettingsMerge
    {
        #region Constants
        /// <summary>Settings file relative to the repository root.</summary>
        public const string RelativePath = ".claude/settings.json";
        /// <summary>Hook spec relative to <c>Studio~</c>.</summary>
        public const string SpecPath = "settings/hooks.json";
        /// <summary>Text that marks a hook command as GameStudioKit's.</summary>
        public const string HookMarker = "gamestudiokit/studio_hooks.py";
        /// <summary>Agent set as the main-thread agent by the default-agent option.</summary>
        public const string DefaultAgent = "producer";
        private const string HooksKey = "hooks";
        private const string AgentKey = "agent";
        private const string CommandKey = "command";
        #endregion

        #region Executes
        /// <summary>
        /// Merges into <paramref name="existing"/> (null when the file does not exist).
        /// Throws <see cref="FormatException"/> when <paramref name="existing"/> or <paramref name="spec"/> is
        /// not a JSON object.
        /// </summary>
        /// <param name="existing">Current settings text, or null.</param>
        /// <param name="spec">The shipped hook spec (<c>{"hooks": {...}}</c>), or null to register nothing.</param>
        /// <param name="registerHooks">Add GameStudioKit's hooks; when false they are only removed.</param>
        /// <param name="defaultAgent">Make <see cref="DefaultAgent"/> the main-thread agent.</param>
        /// <param name="agentSetBefore">GameStudioKit set the agent key in an earlier install.</param>
        public static SettingsMergeResult Merge(string existing, string spec, bool registerHooks, bool defaultAgent,
            bool agentSetBefore)
        {
            JsonObject settings = existing == null ? new JsonObject() : AsObject(SimpleJson.Parse(existing), RelativePath);
            string before = existing == null ? null : SimpleJson.Serialize(settings);
            List<string> notes = new List<string>();

            RemoveOwnHooks(settings);

            if (registerHooks && spec != null)
                AddHooks(settings, AsObject(SimpleJson.Parse(spec), SpecPath));

            bool agentSetAfter = MergeAgent(settings, defaultAgent, agentSetBefore, notes);
            string after = SimpleJson.Serialize(settings);
            bool changed = existing == null ? settings.Count > 0 : after != before;

            return new SettingsMergeResult(changed, after, agentSetAfter, string.Join("; ", notes));
        }
        #endregion

        #region Utilities
        private static void RemoveOwnHooks(JsonObject settings)
        {
            if (!settings.TryGet(HooksKey, out object hooksValue) || !(hooksValue is JsonObject hooks))
                return;

            bool removedAny = false;

            foreach (KeyValuePair<string, object> eventEntry in new List<KeyValuePair<string, object>>(hooks.Entries))
            {
                if (!(eventEntry.Value is List<object> groups))
                    continue;

                bool removedHere = false;

                for (int index = groups.Count - 1; index >= 0; index--)
                {
                    if (!(groups[index] is JsonObject group) || !group.TryGet(HooksKey, out object handlersValue) ||
                        !(handlersValue is List<object> handlers))
                        continue;

                    int removed = handlers.RemoveAll(IsOwnHandler);

                    if (removed == 0)
                        continue;

                    removedHere = true;

                    if (handlers.Count == 0)
                        groups.RemoveAt(index);
                }

                if (removedHere && groups.Count == 0)
                    hooks.Remove(eventEntry.Key);

                removedAny |= removedHere;
            }

            if (removedAny && hooks.Count == 0)
                settings.Remove(HooksKey);
        }

        private static bool IsOwnHandler(object handler) =>
            handler is JsonObject obj && obj.TryGet(CommandKey, out object command) && command is string text &&
            text.IndexOf(HookMarker, StringComparison.Ordinal) >= 0;

        private static void AddHooks(JsonObject settings, JsonObject spec)
        {
            if (!spec.TryGet(HooksKey, out object specHooksValue) || !(specHooksValue is JsonObject specHooks) ||
                specHooks.Count == 0)
                return;

            if (!settings.TryGet(HooksKey, out object hooksValue) || !(hooksValue is JsonObject hooks))
            {
                if (hooksValue != null)
                    throw new FormatException($"{RelativePath}: \"hooks\" is not an object");

                hooks = new JsonObject();
                settings.Set(HooksKey, hooks);
            }

            foreach (KeyValuePair<string, object> eventEntry in specHooks.Entries)
            {
                if (!(eventEntry.Value is List<object> specGroups))
                    continue;

                if (!hooks.TryGet(eventEntry.Key, out object groupsValue) || !(groupsValue is List<object> groups))
                {
                    if (groupsValue != null)
                        throw new FormatException($"{RelativePath}: hooks.{eventEntry.Key} is not an array");

                    groups = new List<object>();
                    hooks.Set(eventEntry.Key, groups);
                }

                groups.AddRange(specGroups);
            }
        }

        private static bool MergeAgent(JsonObject settings, bool defaultAgent, bool agentSetBefore, List<string> notes)
        {
            bool hasAgent = settings.TryGet(AgentKey, out object agentValue);
            bool isOurs = hasAgent && agentValue is string agent && agent == DefaultAgent;

            if (defaultAgent)
            {
                if (!hasAgent)
                {
                    settings.Set(AgentKey, DefaultAgent);

                    return true;
                }

                if (isOurs)
                    return agentSetBefore;

                notes.Add($"\"agent\" is already set to {DescribeValue(agentValue)}; kept, producer not made the default");

                return false;
            }

            if (agentSetBefore && isOurs)
                settings.Remove(AgentKey);

            return false;
        }

        private static string DescribeValue(object value) => value is string text ? $"\"{text}\"" : "a non-string value";

        private static JsonObject AsObject(object value, string name) =>
            value as JsonObject ?? throw new FormatException($"{name} is not a JSON object");
        #endregion
    }

    /// <summary>
    /// Outcome of <see cref="SettingsMerge.Merge"/>.
    /// </summary>
    public readonly struct SettingsMergeResult
    {
        #region ReadonlyFields
        private readonly bool _changed;
        private readonly string _content;
        private readonly bool _agentSet;
        private readonly string _note;
        #endregion

        #region Getters
        /// <summary>True when the file has to be written.</summary>
        public bool Changed => _changed;
        /// <summary>The merged settings text.</summary>
        public string Content => _content;
        /// <summary>GameStudioKit owns the <c>agent</c> key after the merge.</summary>
        public bool AgentSet => _agentSet;
        /// <summary>Anything the user should know (e.g. an agent that was kept); empty otherwise.</summary>
        public string Note => _note;
        #endregion

        #region Constructor
        public SettingsMergeResult(bool changed, string content, bool agentSet, string note)
        {
            _changed = changed;
            _content = content;
            _agentSet = agentSet;
            _note = note;
        }
        #endregion
    }
}
