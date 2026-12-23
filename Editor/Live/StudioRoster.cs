using System;
using System.Collections.Generic;
using System.Linq;

namespace GameStudioKit.Editor.Live
{
    /// <summary>
    /// The studio's departments and their agents in floor-plan order, lead first. Agent names are the file names
    /// in <c>Studio~/agents</c>; an EditMode test keeps the two in step.
    /// </summary>
    public static class StudioRoster
    {
        #region Constants
        private const string NarrativeModule = "modules.narrative_localization";
        #endregion

        #region StaticReadonlyFields
        /// <summary>Every department of the studio.</summary>
        public static readonly IReadOnlyList<StudioDepartment> Departments = new[]
        {
            new StudioDepartment("Management", new StudioDesk("producer"), new StudioDesk("creative-director"),
                new StudioDesk("technical-director")),
            new StudioDepartment("Game Design", new StudioDesk("game-designer"), new StudioDesk("systems-designer"),
                new StudioDesk("level-designer"), new StudioDesk("economy-designer"), new StudioDesk("ux-designer")),
            new StudioDepartment("Engineering", new StudioDesk("lead-programmer"), new StudioDesk("gameplay-programmer"),
                new StudioDesk("ui-programmer"), new StudioDesk("unity-specialist"), new StudioDesk("tools-programmer"),
                new StudioDesk("performance-engineer"), new StudioDesk("ai-programmer", "modules.ai_programmer"),
                new StudioDesk("network-programmer", "modules.network_programmer")),
            new StudioDepartment("Art", new StudioDesk("art-director"), new StudioDesk("2d-artist"),
                new StudioDesk("3d-artist"), new StudioDesk("animator")),
            new StudioDepartment("Technical Art", new StudioDesk("technical-art-lead"), new StudioDesk("shader-artist"),
                new StudioDesk("vfx-artist")),
            new StudioDepartment("Audio", new StudioDesk("audio-director"), new StudioDesk("sound-designer"),
                new StudioDesk("composer")),
            new StudioDepartment("QA", new StudioDesk("qa-lead"), new StudioDesk("qa-tester"),
                new StudioDesk("test-automation-engineer")),
            new StudioDepartment("Publishing & LiveOps", new StudioDesk("publishing-lead"),
                new StudioDesk("monetization-designer"), new StudioDesk("analytics-engineer"),
                new StudioDesk("release-manager"), new StudioDesk("ua-creative-producer", "modules.ua_creative_producer")),
            new StudioDepartment("Narrative & Localization", new StudioDesk("narrative-lead", NarrativeModule),
                new StudioDesk("writer", NarrativeModule), new StudioDesk("localization-specialist", NarrativeModule))
        };

        private static readonly HashSet<string> Names =
            new HashSet<string>(Departments.SelectMany(department => department.Desks).Select(desk => desk.Agent), StringComparer.Ordinal);
        #endregion

        #region Executes
        /// <summary>True when <paramref name="agent"/> has a desk in a department.</summary>
        public static bool Contains(string agent) => agent != null && Names.Contains(agent);
        #endregion
    }

    /// <summary>
    /// One room of the floor plan.
    /// </summary>
    public sealed class StudioDepartment
    {
        #region ReadonlyFields
        private readonly string _name;
        private readonly StudioDesk[] _desks;
        #endregion

        #region Getters
        /// <summary>Department name.</summary>
        public string Name => _name;
        /// <summary>Desks in the room, the lead's first.</summary>
        public IReadOnlyList<StudioDesk> Desks => _desks;
        #endregion

        #region Constructor
        public StudioDepartment(string name, params StudioDesk[] desks)
        {
            _name = name;
            _desks = desks;
        }
        #endregion
    }

    /// <summary>
    /// The desk of one agent.
    /// </summary>
    public sealed class StudioDesk
    {
        #region ReadonlyFields
        private readonly string _agent;
        private readonly string _module;
        #endregion

        #region Getters
        /// <summary>Agent name.</summary>
        public string Agent => _agent;
        /// <summary>Profile key of the optional module the agent belongs to; null for the standing team.</summary>
        public string Module => _module;
        #endregion

        #region Constructor
        public StudioDesk(string agent, string module = null)
        {
            _agent = agent;
            _module = module;
        }
        #endregion
    }
}
