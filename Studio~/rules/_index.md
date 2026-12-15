# rules/ (package-internal)

Installed to `.claude/rules/` (this folder's `gamestudiokit/` becomes `.claude/rules/gamestudiokit/`).
Claude Code loads a rule with `paths:` front matter only when it reads or edits a matching file; globs
are relative to the repository root, so they start with `**/` to work when the Unity project is a
subfolder. Rules also load into non-fork subagents. Keep them short: they cost context every time.

| Rule | Paths |
|---|---|
| `unity-code.md` | `**/Assets/**/*.cs`, `**/Packages/**/*.cs` |
| `editor-code.md` | `**/Editor/**/*.cs` |
| `tests.md` | `**/Tests/**/*.cs`, `**/*Tests.cs` |
| `studio-documents.md` | `Studio/**/*.md` |
| `generated-assets.md` | `**/Assets/_Studio/Staging/**`, the asset lists |
| `shaders.md` | `**/*.shader`, `*.hlsl`, `*.cginc`, `*.shadergraph`, `*.compute` |
