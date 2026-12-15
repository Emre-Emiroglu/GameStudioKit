## [0.1.0] - 2026-12-15

### Added
- Package skeleton (`com.emreemiroglu.gamestudiokit`) with an Editor-only assembly (`GameStudioKit.Editor`)
- Studio installer: *Tools → GameStudioKit → Studio Setup* window with repository-root detection (the Unity project may live in a sub-folder), dry-run preview, install/update, optional `.agents` mirror and overwrite option
- Install manifest (`.claude/gamestudiokit/install-manifest.txt`, `sha256sum` format): updates never replace files the user modified or deleted; files no longer shipped are removed only while unmodified
- Marked `CLAUDE.md` / `AGENTS.md` blocks that leave the rest of the file untouched
- Package skill sync: copies every package's `Skills~/<skill>` into `.claude/skills` (and `.agents/skills`) without replacing user-owned skill folders
- `Installer~/install-studio.sh`: the same installer for shells (bash 3.2+), sharing the manifest format
- `Studio~` source layout and the `Studio/` document skeleton (Head of Studio profile, Design, Technical, Production with `active.md`, Art, Audio)
- EditMode tests for the installer
- AI agent skill `Skills~/unity-game-studio-kit`
- Design decision log `Documentation~/STUDIO-DESIGN.md`, `ROADMAP.md`

### Changed
- N/A

### Fixed
- N/A

### Removed
- N/A
