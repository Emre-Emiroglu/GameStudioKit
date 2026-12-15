# library/ (package-internal)

Installed to `.claude/gamestudiokit/`. Shared material that agents and skills read on demand:

| Folder | Content |
|---|---|
| `templates/` | concept, GDD, system, TDD, budgets, backlog, ADR, gate review, art bible, audio bible, asset list |
| `knowledge/` | Checklists distilled from the Head of Studio's notes: `principles-and-architecture`, `design-patterns`, `cpu-memory-optimization`, `gpu-ui-mobile-optimization`, `unity-runtime-and-services`, `asset-pipeline` |
| `profiles/stacks/` | Stack profiles: `core-game-template` (default), `generic-unity` |
| `providers/` | Asset-generation adapters: `index` (capabilities, choice, paid approval, provenance), `ludo`, `meshy`, `elevenlabs`, `unity-ai`, `local` (+ `local/placeholder.py`) |
