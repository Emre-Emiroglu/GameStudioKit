using System.Collections.Generic;
using System.Linq;

namespace GameStudioKit.Editor.Installation
{
    /// <summary>
    /// The result of <see cref="StudioInstaller.CreatePlan"/>: every action and the manifest to save after
    /// applying them. Creating a plan never touches the disk, so it doubles as a dry run.
    /// </summary>
    public sealed class InstallPlan
    {
        #region ReadonlyFields
        private readonly List<InstallAction> _actions;
        private readonly InstallManifest _manifest;
        #endregion

        #region Getters
        /// <summary>Planned actions in install order.</summary>
        public IReadOnlyList<InstallAction> Actions => _actions;
        /// <summary>Manifest describing the managed files after the plan is applied.</summary>
        public InstallManifest Manifest => _manifest;
        /// <summary>True when applying the plan would write or delete at least one file.</summary>
        public bool HasChanges => _actions.Any(action => action.ChangesDisk);
        #endregion

        #region Constructor
        public InstallPlan(List<InstallAction> actions, InstallManifest manifest)
        {
            _actions = actions;
            _manifest = manifest;
        }
        #endregion

        #region Executes
        /// <summary>Number of actions of <paramref name="kind"/>.</summary>
        public int Count(InstallActionKind kind) => _actions.Count(action => action.Kind == kind);
        #endregion
    }
}
