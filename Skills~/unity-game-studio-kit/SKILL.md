---
name: unity-game-studio-kit
description: Install, update and troubleshoot the GameStudioKit agent-based game studio (com.emreemiroglu.gamestudiokit) in a Unity project. Use whenever the user wants to set up or update the studio, sync package skills, choose where the studio is installed (repository root vs Unity project folder), run the installer without Unity (Installer~/install-studio.sh), or understand what the installer changed. Also use when agents or skills of the studio are missing in Claude Code, an update did not change a file, CLAUDE.md or AGENTS.md lost or duplicated the studio block, a package skill was not synced, or the code references StudioInstaller, InstallPlan, InstallManifest, PackageSkillSync, StudioSetupWindow or the GameStudioKit.Editor namespace.
---

# GameStudioKit (install, update, troubleshoot)

GameStudioKit (`com.emreemiroglu.gamestudiokit`) is an Editor-only Unity package. It has no runtime code:
it installs an agent-based game studio (Claude Code agents, skills, rules, hooks, templates, a `Studio/`
document skeleton and blocks in `CLAUDE.md` / `AGENTS.md`) from its `Studio~` folder into the
**repository root**. The user is the **Head of Studio**; the studio itself is described in the installed
`CLAUDE.md` block and `.claude/agents/`.

## Hard rules

1. **Install into the repository root, not the Unity project folder.** Claude Code reads `.claude/` and
   `CLAUDE.md` where it starts. The installer walks up from the Unity project to the folder holding `.git`;
   CoreGameTemplate keeps its Unity project in `core-game-template/`, so the studio goes one level up.
2. **Never edit installed managed files to "update" them, and never edit the package.** The package is
   read-only under `Library/PackageCache`. Update by running the installer again.
3. **Respect the manifest.** `.claude/gamestudiokit/install-manifest.txt` (`<sha256>  <path>`) records what
   was installed. A managed file whose hash differs from the manifest was modified by the user and is kept
   on update; a recorded file that is missing was deleted by the user and is not restored. Only
   *Overwrite files I modified or deleted* / `--overwrite` replaces them — ask the user first.
4. **Seed files are the user's.** Everything under `Studio/` (including `head-of-studio.md` and
   `Production/active.md`) is written once and never updated.
5. **CLAUDE.md / AGENTS.md: only the block changes.** The text between
   `<!-- GameStudioKit:begin … -->` and `<!-- GameStudioKit:end -->` is replaced; everything else is kept.
   Tell the user to write their own notes outside the markers.
6. **Package skills are copies.** *Sync Package Skills* / `--sync-package-skills <unity-project>` copies each
   package's `Skills~/<skill>` into `.claude/skills` (and `.agents/skills`), replacing earlier synced copies
   but never a skill folder the user created with the same name. Re-sync after updating packages.
7. **`.claude/settings.json`: only GameStudioKit's hook entries change.** Hook handlers whose command contains
   `gamestudiokit/studio_hooks.py` are replaced on every install (removed with *Register studio hooks* off /
   `--no-hooks`); every other setting and hook is kept. `"agent": "producer"` is added only with *Make the
   producer the default agent* / `--default-agent` and never over an agent the user set. Never hand-edit
   GameStudioKit's hook entries — change the options and install again.

## Workflow

1. Check the package is installed: `com.emreemiroglu.gamestudiokit` in `Packages/manifest.json`. If not:
   *Package Manager → Add package from git URL* → `https://github.com/Emre-Emiroglu/GameStudioKit.git`.
2. Preview first: *Tools → GameStudioKit → Studio Setup* shows the plan, or run
   `bash <package>/Installer~/install-studio.sh --dry-run` from inside the repository.
   The package path is `<unity-project>/Library/PackageCache/com.emreemiroglu.gamestudiokit@<hash>/`
   (or `<unity-project>/Packages/com.emreemiroglu.gamestudiokit/` when embedded).
3. Apply (*Install / Update Studio*, or the script without `--dry-run`), then sync package skills.
4. Report what was created, updated, removed and kept (with reasons), then tell the user to start Claude
   Code in the repository root and run `/studio-start`.

## Installer actions

| Action | Meaning |
|---|---|
| Create | File did not exist and was written |
| Update | Installed earlier, unmodified, package ships a newer version |
| Overwrite | Modified by the user, replaced because overwriting was requested |
| Delete | No longer shipped and unmodified |
| Unchanged | Already up to date (hidden in the preview) |
| Skip | Kept: modified or deleted by the user, a same-named user file, a no-longer-shipped modified file, or an existing seed file |

## Troubleshooting

| Symptom | Cause → fix |
|---|---|
| Agents/skills don't appear in Claude Code | Claude Code started in the Unity sub-folder, or the studio was installed into the Unity folder. Start Claude Code in the repository root; check the *Repository root* field. |
| An update did not change a file | The file was modified (or deleted) after install, so it is kept. Diff it against `Studio~` in the package; merge by hand or use overwrite. |
| A file "already exists and was not installed by GameStudioKit" | A user file with the same path existed before the first install. Rename or merge it, then install again. |
| Studio block appears twice in CLAUDE.md | A marker line was edited or removed. Keep one begin/end pair, delete the other copy, install again. |
| A package skill was skipped | A user-made skill folder with the same name exists in `.claude/skills`, or two packages ship the same skill name. |
| "studio source folder was not found" | The package was copied into `Assets/` by hand: the `Studio~` folder is not imported by Unity. Install through the Package Manager, or import the release's `.unitypackage` (it has `StudioSource/`). |
| Hooks do nothing (no studio state at session start, no write guards) | Python 3 is not on the PATH as `python3` or `python` (the hooks stay silent by design), the hooks were not registered (check `.claude/settings.json` for `gamestudiokit/studio_hooks.py`), or `.claude/hooks/gamestudiokit/studio_hooks.py` was deleted. Run `/hooks` in Claude Code to see what is registered. On Windows, Claude Code needs Git Bash for the hook command. |
| `.claude/settings.json` Skip "not valid JSON" | The file has a syntax error (comments and trailing commas are not JSON). Fix it and install again; nothing was changed. |
| Claude asks before writing a studio document or a `.claude/` file | The ownership and protected-file hooks: a subagent wrote outside its department, or an installed/managed file, `.meta` guid, `ProjectVersion.txt` or secret file is being changed. Approve if intended. |
| Studio Floor stays empty | `.claude/settings.json` has no `studio_hooks.py" live-event` entries (install again with *Register studio hooks* on, then restart Claude Code), Python 3 is not on the PATH, or Claude Code runs in another folder or worktree. |
| Studio Floor chat says "Not listening yet" | The session has not finished a turn since the chat was turned on, was interrupted, or has been idle for over four hours. Write once in Claude Code. `claude -p` runs never listen. |
| Dashboard shows "not set up" | No `Studio/head-of-studio.md` in the repository root, or the profile is still the template. Install with Studio Setup and run `/studio-start`. |
| No *Sync to TaskManagement* button / menu item | TaskManagement is not installed as a package (`com.emreemiroglu.taskmanagement` in `Packages/manifest.json`); a `.unitypackage` copy in `Assets/` is not detected. |
| A task edited in the TaskManagement window changed back | The sync is one-way: `Studio/Production/backlog.md` is the source of truth. Change the backlog through the studio, then sync again. |
| Script: `sha256sum or shasum is required` | Install coreutils (Linux) or use Git Bash (Windows). |
