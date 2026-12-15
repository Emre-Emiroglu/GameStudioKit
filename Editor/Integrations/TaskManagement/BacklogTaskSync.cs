using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GameStudioKit.Editor.Documents;
using GameStudioKit.Editor.Installation;
using TaskManagement.Editor.Controllers;
using TaskManagement.Editor.Data;
using TaskManagement.Editor.Enums;
using TaskManagement.Editor.Utilities;
using UnityEditor;
using UnityEngine;

namespace GameStudioKit.Editor.Integrations
{
    /// <summary>
    /// Writes <c>Studio/Production/backlog.md</c> into the TaskManagement project <c>Studio Backlog</c>, one task
    /// asset per backlog task (asset name = task ID), following <see cref="BacklogTaskMapping"/>. One-way: the
    /// backlog is the source of truth and edits made to synced tasks in the TaskManagement window are replaced by
    /// the next sync. Compiled only when the <c>com.emreemiroglu.taskmanagement</c> package is installed.
    /// </summary>
    public static class BacklogTaskSync
    {
        #region Constants
        /// <summary>Menu item that runs the sync; the dashboard calls it by this path.</summary>
        public const string MenuPath = "Tools/GameStudioKit/Sync Backlog to TaskManagement";
        private const string DialogTitle = "Sync Backlog to TaskManagement";
        private const string NoBacklogMessage = "There is no Studio/Production/backlog.md yet. Create it with /backlog after the TDD gate.";
        private const string TasksFolder = "Tasks";
        #endregion

        #region Core
        [MenuItem(MenuPath, false, 1100)]
        private static void SyncFromMenu()
        {
            string repositoryRoot = StudioPaths.FindRepositoryRoot(Directory.GetParent(Application.dataPath)?.FullName);

            if (!File.Exists(StudioPaths.ToAbsolute(repositoryRoot, BacklogDocument.RelativePath)))
            {
                EditorUtility.DisplayDialog(DialogTitle, NoBacklogMessage, "OK");

                return;
            }

            List<TaskSyncAction> actions = Sync(repositoryRoot);
            string summary = Summarize(actions);

            Debug.Log($"[GameStudioKit] {DialogTitle}: {summary}\n" +
                      string.Join("\n", actions.Where(action => action.Kind != TaskSyncKind.Unchanged)));
            EditorUtility.DisplayDialog(DialogTitle,
                $"{summary}\n\nOpen Tools → Task Management Editor and select the project \"{BacklogTaskMapping.ProjectName}\".",
                "OK");
        }
        #endregion

        #region Executes
        /// <summary>Syncs the backlog of <paramref name="repositoryRoot"/> and returns what was done.</summary>
        public static List<TaskSyncAction> Sync(string repositoryRoot)
        {
            string text = File.ReadAllText(StudioPaths.ToAbsolute(repositoryRoot, BacklogDocument.RelativePath));
            ProjectData project = FindOrCreateProject();
            project.Tasks ??= new List<TaskData>();
            project.Tasks.RemoveAll(task => !task);

            Dictionary<string, TaskData> assets = new Dictionary<string, TaskData>();

            foreach (TaskData task in project.Tasks)
                assets[Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(task))] = task;

            List<TaskSyncAction> actions = BacklogTaskMapping.Plan(BacklogDocument.Parse(text),
                assets.ToDictionary(pair => pair.Key, pair => Read(pair.Value)));
            string tasksPath = $"{ProjectController.TaskManagementProjectsPath}{BacklogTaskMapping.ProjectName}/{TasksFolder}";

            foreach (TaskSyncAction action in actions)
            {
                switch (action.Kind)
                {
                    case TaskSyncKind.Create:
                        TaskData created = EditorAssetUtility.CreateOrLoadAsset<TaskData>(tasksPath, action.Name);
                        Write(created, action.Task);

                        if (!project.Tasks.Contains(created))
                            project.Tasks.Add(created);
                        break;
                    case TaskSyncKind.Update:
                        Write(assets[action.Name], action.Task);
                        break;
                    case TaskSyncKind.Delete:
                        TaskData removed = assets[action.Name];
                        project.Tasks.Remove(removed);
                        AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(removed));
                        break;
                }
            }

            EditorUtility.SetDirty(project);
            AssetDatabase.SaveAssets();

            return actions;
        }
        #endregion

        #region Utilities
        private static ProjectData FindOrCreateProject()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:ProjectData"))
            {
                ProjectData existing = AssetDatabase.LoadAssetAtPath<ProjectData>(AssetDatabase.GUIDToAssetPath(guid));

                if (existing && existing.ProjectName == BacklogTaskMapping.ProjectName)
                    return existing;
            }

            string name = BacklogTaskMapping.ProjectName;
            ProjectData project = EditorAssetUtility.CreateOrLoadAsset<ProjectData>(
                $"{ProjectController.TaskManagementProjectsPath}{name}", name);
            project.ProjectName = name;
            project.Tasks ??= new List<TaskData>();

            return project;
        }

        private static SyncedTask Read(TaskData task) =>
            new SyncedTask(task.Title, task.Description, (TaskSyncStatus)(int)task.Status,
                (TaskSyncPriority)(int)task.Priority, task.Category, task.Assignee, task.DueDate);

        private static void Write(TaskData task, SyncedTask fields)
        {
            task.Title = fields.Title;
            task.Description = fields.Description;
            task.Status = (TaskStatus)(int)fields.Status;
            task.Priority = (TaskPriority)(int)fields.Priority;
            task.Category = fields.Category;
            task.Assignee = fields.Assignee;
            task.DueDate = fields.DueDate;
            EditorUtility.SetDirty(task);
        }

        private static string Summarize(List<TaskSyncAction> actions)
        {
            StringBuilder builder = new StringBuilder();

            foreach (TaskSyncKind kind in new[] { TaskSyncKind.Create, TaskSyncKind.Update, TaskSyncKind.Delete, TaskSyncKind.Unchanged, TaskSyncKind.Keep })
            {
                int count = actions.Count(action => action.Kind == kind);

                if (count > 0)
                    builder.Append(builder.Length > 0 ? ", " : string.Empty).Append(kind).Append(' ').Append(count);
            }

            return builder.Length > 0 ? builder.ToString() : "the backlog has no tasks";
        }
        #endregion
    }
}
