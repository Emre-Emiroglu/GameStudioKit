# Studio~ (package-internal)

Everything in this folder is installed into the repository by *Tools → GameStudioKit → Studio Setup*
or `Installer~/install-studio.sh`. Unity ignores folders ending in `~`, so nothing here is imported.
Files whose name starts with `_` (like this one) document the package and are never installed.

| Folder | Installed to | How |
|---|---|---|
| `agents/` | `.claude/agents/` | managed |
| `skills/` | `.claude/skills/` (+ `.agents/skills/` with the mirror option) | managed |
| `rules/` | `.claude/rules/` | managed |
| `hooks/` | `.claude/hooks/` | managed |
| `library/` | `.claude/gamestudiokit/` (templates, knowledge, stack profiles, generation providers) | managed |
| `seed/` | repository root (`Studio/…`) | seed |
| `blocks/CLAUDE.md` | block inside `CLAUDE.md` | block |
| `blocks/AGENTS.md` | block inside `AGENTS.md` (mirror option) | block |

- **managed**: tracked in `.claude/gamestudiokit/install-manifest.txt`; updated while unmodified; a file
  the user modified or deleted is kept; a file the package stops shipping is removed while unmodified.
- **seed**: written once when missing, never updated (the user owns it from then on).
- **block**: only the text between the `<!-- GameStudioKit:begin … -->` and `<!-- GameStudioKit:end -->`
  markers is replaced.
