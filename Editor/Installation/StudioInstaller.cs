using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace GameStudioKit.Editor.Installation
{
    /// <summary>
    /// Installs and updates the studio (agents, skills, rules, hooks, library, seed files and the CLAUDE.md /
    /// AGENTS.md blocks) from a package's <c>Studio~</c> folder into a repository. Has no Unity dependency so it
    /// can be tested with plain files.
    /// <para>Managed files are tracked in <see cref="InstallManifest"/>. A file the user modified or deleted is
    /// kept as it is unless <see cref="InstallOptions.OverwriteModified"/> is set; a file the package stops
    /// shipping is removed only while unmodified.</para>
    /// </summary>
    public sealed class StudioInstaller
    {
        #region Constants
        private const string ReasonModified = "modified by you, kept";
        private const string ReasonDeleted = "deleted by you, not restored";
        private const string ReasonNotOurs = "a file with this name already exists and was not installed by GameStudioKit, kept";
        private const string ReasonOrphanModified = "no longer shipped, kept because you modified it";
        private const string ReasonSeedExists = "seed file exists, never updated";
        private const string ReasonOverwriteModified = "your changes are replaced";
        private const string ReasonOrphan = "no longer shipped";
        private const string ReasonInvalidSettings = "not valid JSON, hooks not registered — fix the file and install again";
        private static readonly string[] IgnoredFileNames = { ".DS_Store", "Thumbs.db" };
        #endregion

        #region ReadonlyFields
        private readonly string _sourceRoot;
        private readonly string _repositoryRoot;
        private readonly InstallOptions _options;
        #endregion

        #region Getters
        /// <summary>Absolute path of the package's <c>Studio~</c> folder.</summary>
        public string SourceRoot => _sourceRoot;
        /// <summary>Absolute path of the repository the studio is installed into.</summary>
        public string RepositoryRoot => _repositoryRoot;
        #endregion

        #region Constructor
        public StudioInstaller(string sourceRoot, string repositoryRoot, InstallOptions options)
        {
            _sourceRoot = Path.GetFullPath(sourceRoot);
            _repositoryRoot = Path.GetFullPath(repositoryRoot);
            _options = options;
        }
        #endregion

        #region Core
        /// <summary>Plans the install without touching the disk.</summary>
        public InstallPlan CreatePlan()
        {
            if (!Directory.Exists(_sourceRoot))
                throw new DirectoryNotFoundException($"Studio source folder not found: {_sourceRoot}");

            InstallManifest previous = InstallManifest.Load(_repositoryRoot);
            InstallManifest next = new InstallManifest();
            HashSet<string> shipped = new HashSet<string>(StringComparer.Ordinal);
            List<InstallAction> actions = new List<InstallAction>();

            foreach (LayoutRule rule in StudioLayout.All)
            {
                if (rule.AgentsMirror && !_options.IncludeAgentsMirror)
                    continue;

                switch (rule.Category)
                {
                    case InstallCategory.Managed:
                        foreach ((string source, string target) in EnumerateFiles(rule))
                        {
                            shipped.Add(target);
                            actions.Add(PlanManaged(source, target, previous, next));
                        }
                        break;
                    case InstallCategory.Seed:
                        foreach ((string source, string target) in EnumerateFiles(rule))
                            actions.Add(PlanSeed(source, target));
                        break;
                    case InstallCategory.Block:
                        string blockSource = ToSourcePath(rule.Source);

                        if (File.Exists(blockSource))
                            actions.Add(PlanBlock(blockSource, rule.Target));
                        break;
                }
            }

            actions.Add(PlanSettings(previous, next));

            foreach (KeyValuePair<string, string> entry in previous.Entries.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                if (shipped.Contains(entry.Key))
                    continue;

                InstallAction orphan = PlanOrphan(entry.Key, entry.Value);

                if (orphan.Kind != InstallActionKind.Unchanged)
                    actions.Add(orphan);
            }

            return new InstallPlan(actions, next);
        }

        /// <summary>Applies <paramref name="plan"/> and saves its manifest.</summary>
        public void Apply(InstallPlan plan)
        {
            foreach (InstallAction action in plan.Actions)
            {
                string target = StudioPaths.ToAbsolute(_repositoryRoot, action.TargetPath);

                switch (action.Kind)
                {
                    case InstallActionKind.Create:
                    case InstallActionKind.Update:
                    case InstallActionKind.Overwrite:
                        Directory.CreateDirectory(Path.GetDirectoryName(target) ?? _repositoryRoot);

                        if (action.Category == InstallCategory.Block || action.Category == InstallCategory.Settings)
                            File.WriteAllText(target, action.Content, new UTF8Encoding(false));
                        else
                            File.Copy(action.SourcePath, target, true);
                        break;
                    case InstallActionKind.Delete:
                        File.Delete(target);
                        break;
                }
            }

            plan.Manifest.Save(_repositoryRoot, _options.PackageVersion);
        }
        #endregion

        #region Planning
        private InstallAction PlanManaged(string source, string target, InstallManifest previous, InstallManifest next)
        {
            string sourceHash = FileHashUtility.HashFile(source);
            string recorded = previous.Get(target);
            string absolute = StudioPaths.ToAbsolute(_repositoryRoot, target);

            if (!File.Exists(absolute))
            {
                if (recorded != null && !_options.OverwriteModified)
                {
                    next.Set(target, recorded);

                    return Managed(InstallActionKind.Skip, source, target, ReasonDeleted);
                }

                next.Set(target, sourceHash);

                return Managed(InstallActionKind.Create, source, target);
            }

            string diskHash = FileHashUtility.HashFile(absolute);

            if (diskHash == sourceHash)
            {
                next.Set(target, sourceHash);

                return Managed(InstallActionKind.Unchanged, source, target);
            }

            if (recorded != null && diskHash == recorded)
            {
                next.Set(target, sourceHash);

                return Managed(InstallActionKind.Update, source, target);
            }

            if (_options.OverwriteModified)
            {
                next.Set(target, sourceHash);

                return Managed(InstallActionKind.Overwrite, source, target, ReasonOverwriteModified);
            }

            if (recorded == null)
                return Managed(InstallActionKind.Skip, source, target, ReasonNotOurs);

            next.Set(target, recorded);

            return Managed(InstallActionKind.Skip, source, target, ReasonModified);
        }

        private InstallAction PlanOrphan(string target, string recorded)
        {
            string absolute = StudioPaths.ToAbsolute(_repositoryRoot, target);

            if (!File.Exists(absolute))
                return Managed(InstallActionKind.Unchanged, string.Empty, target);

            return FileHashUtility.HashFile(absolute) == recorded
                ? Managed(InstallActionKind.Delete, string.Empty, target, ReasonOrphan)
                : Managed(InstallActionKind.Skip, string.Empty, target, ReasonOrphanModified);
        }

        private InstallAction PlanSeed(string source, string target) =>
            File.Exists(StudioPaths.ToAbsolute(_repositoryRoot, target))
                ? new InstallAction(InstallActionKind.Unchanged, InstallCategory.Seed, source, target, ReasonSeedExists)
                : new InstallAction(InstallActionKind.Create, InstallCategory.Seed, source, target);

        private InstallAction PlanSettings(InstallManifest previous, InstallManifest next)
        {
            string target = SettingsMerge.RelativePath;
            string absolute = StudioPaths.ToAbsolute(_repositoryRoot, target);
            string specPath = ToSourcePath(SettingsMerge.SpecPath);
            string existing = File.Exists(absolute) ? File.ReadAllText(absolute) : null;
            string spec = File.Exists(specPath) ? File.ReadAllText(specPath) : null;
            next.DefaultAgentSet = previous.DefaultAgentSet;

            SettingsMergeResult result;

            try
            {
                result = SettingsMerge.Merge(existing, spec, _options.RegisterHooks, _options.DefaultAgent,
                    previous.DefaultAgentSet);
            }
            catch (FormatException exception)
            {
                return new InstallAction(InstallActionKind.Skip, InstallCategory.Settings, specPath, target,
                    $"{ReasonInvalidSettings} ({exception.Message})");
            }

            next.DefaultAgentSet = result.AgentSet;

            InstallActionKind kind = !result.Changed
                ? InstallActionKind.Unchanged
                : existing == null ? InstallActionKind.Create : InstallActionKind.Update;

            return new InstallAction(kind, InstallCategory.Settings, specPath, target, result.Note, result.Content);
        }

        private InstallAction PlanBlock(string source, string target)
        {
            string absolute = StudioPaths.ToAbsolute(_repositoryRoot, target);
            bool exists = File.Exists(absolute);
            string existing = exists ? File.ReadAllText(absolute) : string.Empty;
            string merged = ManagedBlock.Merge(existing, File.ReadAllText(source));

            InstallActionKind kind = !exists
                ? InstallActionKind.Create
                : merged == existing ? InstallActionKind.Unchanged : InstallActionKind.Update;

            return new InstallAction(kind, InstallCategory.Block, source, target, string.Empty, merged);
        }
        #endregion

        #region Utilities
        private IEnumerable<(string source, string target)> EnumerateFiles(LayoutRule rule)
        {
            string folder = ToSourcePath(rule.Source);

            if (!Directory.Exists(folder))
                yield break;

            IEnumerable<string> files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
                .Select(file => StudioPaths.GetRelativePath(folder, file))
                .Where(relative => !IsIgnored(relative))
                .OrderBy(relative => relative, StringComparer.Ordinal);

            foreach (string relative in files)
                yield return (Path.Combine(folder, relative), StudioLayout.Join(rule.Target, relative));
        }

        private string ToSourcePath(string relative) =>
            Path.Combine(_sourceRoot, relative.Replace('/', Path.DirectorySeparatorChar));

        private static bool IsIgnored(string relativePath)
        {
            string name = Path.GetFileName(relativePath);

            return name.StartsWith(StudioLayout.InternalFilePrefix, StringComparison.Ordinal) ||
                   name.EndsWith(".meta", StringComparison.Ordinal) ||
                   IgnoredFileNames.Contains(name);
        }

        private static InstallAction Managed(InstallActionKind kind, string source, string target, string reason = "") =>
            new InstallAction(kind, InstallCategory.Managed, source, target, reason);
        #endregion
    }
}
