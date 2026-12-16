# hooks/ (package-internal)

`gamestudiokit/studio_hooks.py` (Python 3, standard library only) is installed to
`.claude/hooks/gamestudiokit/` and registered in `.claude/settings.json` from `settings/hooks.json`:

| Subcommand | Event | What it does |
|---|---|---|
| `session-start` | SessionStart | Prints profile essentials, `active.md`, tasks in `review`, open critical/P0 bugs and staged assets without provenance into the context; suggests `/studio-start` when there is no profile. |
| `pre-write` | PreToolUse (Write, Edit, MultiEdit, NotebookEdit) | Denies writes into `Library/PackageCache/`; asks the Head of Studio before writing `ProjectVersion.txt`, secret/signing files, installer-managed files, a `.meta` with a different guid, or a studio document outside a subagent's department. |
| `post-write` | PostToolUse (same tools) | Adds a note when content outside staging references staged assets, or a staged file has no provenance line. |

Fail-safe: any error exits 0 without output, and the command ends with `|| true`, so a missing Python or
a broken script never blocks a session. Ownership is checked only for subagents (input with `agent_id`).
