using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameStudioKit.Editor.Installation;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace GameStudioKit.Editor.Windows
{
    /// <summary>
    /// Tools → GameStudioKit → Studio Setup: previews and applies the studio install into the repository root,
    /// and syncs the agent skills shipped by the project's packages.
    /// </summary>
    public sealed class StudioSetupWindow : EditorWindow
    {
        #region Constants
        private const string MenuItem = "Tools/GameStudioKit/Studio Setup";
        private const string Name = "Studio Setup";
        private const float MinWidth = 520;
        private const float MinHeight = 420;
        private const string IncludeAgentsMirrorKey = "GameStudioKit.IncludeAgentsMirror";
        private const string RegisterHooksKey = "GameStudioKit.RegisterHooks";
        private const string PackageNotFoundMessage = "GameStudioKit's studio source folder was not found. Install the package through the Package Manager (git URL), or import the .unitypackage from the GitHub release (it installs into Assets/GameStudioKit with a StudioSource folder).";
        private const string OverwriteDialogTitle = "Overwrite your changes?";
        private const string OverwriteDialogMessage = "Files you modified or deleted in .claude/ will be replaced by the package versions. This cannot be undone without version control.";
        private const string NextStepMessage = "Start the studio from the repository root with 'claude --agent producer' (or just 'claude' when the producer is the default agent) and run /studio-start.";
        private const string NoPackageSkillsMessage = "No package ships a Skills~ folder.";
        #endregion

        #region Fields
        private string _repositoryRoot;
        private bool _includeAgentsMirror;
        private bool _overwriteModified;
        private bool _registerHooks;
        private bool _defaultAgent;
        private InstallPlan _plan;
        private string _error;
        private Vector2 _scroll;
        private readonly List<string> _log = new List<string>();
        #endregion

        #region Core
        [MenuItem(MenuItem)]
        public static void ShowWindow()
        {
            StudioSetupWindow window = GetWindow<StudioSetupWindow>(Name);
            window.minSize = new Vector2(MinWidth, MinHeight);
        }

        private void OnEnable()
        {
            _repositoryRoot = StudioPaths.FindRepositoryRoot(GetUnityProjectRoot());
            _includeAgentsMirror = EditorPrefs.GetBool(IncludeAgentsMirrorKey, true);
            _registerHooks = EditorPrefs.GetBool(RegisterHooksKey, true);
            _defaultAgent = !string.IsNullOrEmpty(_repositoryRoot) && InstallManifest.Load(_repositoryRoot).DefaultAgentSet;
            RefreshPlan();
        }

        private void OnGUI()
        {
            StudioPackage package = StudioPackage.Find();

            if (package == null)
            {
                EditorGUILayout.HelpBox(PackageNotFoundMessage, MessageType.Error);

                return;
            }

            DrawHeader(package);
            DrawOptions();
            DrawPlan();
            DrawButtons(package);
            DrawLog();
        }
        #endregion

        #region Drawing
        private void DrawHeader(StudioPackage package)
        {
            EditorGUILayout.LabelField("GameStudioKit", package.FromPackageManager ? package.Version : $"{package.Version} (Assets copy)",
                EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Unity project", GetUnityProjectRoot());

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Repository root", _repositoryRoot);

                if (!GUILayout.Button("Change…", GUILayout.Width(80)))
                    return;

                string selected = EditorUtility.OpenFolderPanel("Repository root", _repositoryRoot, string.Empty);

                if (string.IsNullOrEmpty(selected))
                    return;

                _repositoryRoot = selected;
                RefreshPlan();
            }
        }

        private void DrawOptions()
        {
            EditorGUI.BeginChangeCheck();

            _includeAgentsMirror = EditorGUILayout.ToggleLeft(
                "Mirror skills into .agents/skills and add an AGENTS.md block (Codex, Cursor, Gemini…)",
                _includeAgentsMirror);
            _registerHooks = EditorGUILayout.ToggleLeft(
                "Register studio hooks in .claude/settings.json (session state, write guards; needs Python 3)",
                _registerHooks);
            _defaultAgent = EditorGUILayout.ToggleLeft(
                "Make the producer the default agent (\"agent\": \"producer\" in .claude/settings.json)",
                _defaultAgent);
            _overwriteModified = EditorGUILayout.ToggleLeft(
                "Overwrite files I modified or deleted", _overwriteModified);

            if (!EditorGUI.EndChangeCheck())
                return;

            EditorPrefs.SetBool(IncludeAgentsMirrorKey, _includeAgentsMirror);
            EditorPrefs.SetBool(RegisterHooksKey, _registerHooks);
            RefreshPlan();
        }

        private void DrawPlan()
        {
            EditorGUILayout.Space();

            if (!string.IsNullOrEmpty(_error))
            {
                EditorGUILayout.HelpBox(_error, MessageType.Error);

                return;
            }

            if (_plan == null)
                return;

            EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(string.Join("   ", Enum.GetValues(typeof(InstallActionKind))
                .Cast<InstallActionKind>()
                .Select(kind => $"{kind}: {_plan.Count(kind)}")));

            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.MinHeight(160));

            foreach (InstallAction action in _plan.Actions.Where(action => action.Kind != InstallActionKind.Unchanged))
                EditorGUILayout.LabelField(action.ToString(), EditorStyles.miniLabel);

            EditorGUILayout.EndScrollView();
        }

        private void DrawButtons(StudioPackage package)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Refresh Preview"))
                    RefreshPlan();

                using (new EditorGUI.DisabledScope(_plan == null || !_plan.HasChanges))
                {
                    if (GUILayout.Button("Install / Update Studio"))
                        Install(package);
                }

                if (GUILayout.Button("Sync Package Skills"))
                    SyncPackageSkills();
            }
        }

        private void DrawLog()
        {
            if (_log.Count == 0)
                return;

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(string.Join("\n", _log), MessageType.Info);
        }
        #endregion

        #region Executes
        private void RefreshPlan()
        {
            _plan = null;
            _error = null;

            StudioInstaller installer = CreateInstaller(StudioPackage.Find());

            if (installer == null)
                return;

            try
            {
                _plan = installer.CreatePlan();
            }
            catch (Exception exception)
            {
                _error = exception.Message;
            }
        }

        private void Install(StudioPackage package)
        {
            if (_overwriteModified && _plan.Count(InstallActionKind.Overwrite) > 0 &&
                !EditorUtility.DisplayDialog(OverwriteDialogTitle, OverwriteDialogMessage, "Overwrite", "Cancel"))
                return;

            StudioInstaller installer = CreateInstaller(package);

            installer.Apply(_plan);

            _log.Clear();
            _log.Add($"Installed GameStudioKit {package.Version}: {_plan.Count(InstallActionKind.Create)} created, " +
                     $"{_plan.Count(InstallActionKind.Update) + _plan.Count(InstallActionKind.Overwrite)} updated, " +
                     $"{_plan.Count(InstallActionKind.Delete)} removed, {_plan.Count(InstallActionKind.Skip)} kept.");
            _log.Add(NextStepMessage);

            RefreshPlan();
        }

        private void SyncPackageSkills()
        {
            IEnumerable<string> roots = PackageInfo.GetAllRegisteredPackages()
                .Where(package => !string.IsNullOrEmpty(package.resolvedPath))
                .Select(package => package.resolvedPath);

            List<string> report = PackageSkillSync.Sync(roots, _repositoryRoot, _includeAgentsMirror);

            _log.Clear();

            if (report.Count == 0)
                _log.Add(NoPackageSkillsMessage);
            else
                _log.AddRange(report);
        }
        #endregion

        #region Utilities
        private StudioInstaller CreateInstaller(StudioPackage package)
        {
            if (package == null)
                return null;

            InstallOptions options = new InstallOptions(_includeAgentsMirror, _overwriteModified, package.Version,
                _registerHooks, _defaultAgent);

            return new StudioInstaller(package.SourceRoot, _repositoryRoot, options);
        }

        private static string GetUnityProjectRoot() => Directory.GetParent(Application.dataPath)?.FullName;
        #endregion
    }
}
