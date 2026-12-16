# skills/ (package-internal)

Workflow skills (`<name>/SKILL.md`), invoked as slash commands, run by the producer in the main session.
Each skill names the agents it coordinates and the `Studio/` documents it reads and writes.

| Skill | Since | Purpose |
|---|---|---|
| `studio-protocol` | 0.2.0 | Preloaded protocol (not user-invocable) |
| `studio-start` | 0.2.0 | Detect the project, write the Head of Studio profile |
| `brainstorm` | 0.2.0 | Concept pitches → `Studio/Design/concept.md` |
| `gate-check` | 0.2.0 | Phase gates with reviewer verdicts |
| `gdd` | 0.3.0 | GDD + system documents |
| `tdd` | 0.3.0 | TDD, budgets, risks, ADRs |
| `backlog` | 0.3.0 | ID'd task breakdown → `Studio/Production/backlog.md` |
| `dev-task` | 0.3.0 | One task: plan → code (+ tests per `testing`) → verify → review → manual check → close |
| `review-code` | 0.3.0 | Studio code review (named so it does not clash with Claude Code's built-in `/code-review`) |
| `studio-status` | 0.3.0 | Read-only status report |

| `art-bible` | 0.4.0 | Art direction → `Studio/Art/art-bible.md` |
| `audio-bible` | 0.4.0 | Audio direction → `Studio/Audio/audio-bible.md` |
| `asset-list` | 0.4.0 | ID'd art/audio asset lists with specs and prompts |
| `generate-asset` | 0.4.0 | Batch → cost approval → generation into staging → validation |
| `asset-review` | 0.4.0 | Head of Studio review → promotion from staging |
| `bug` | 0.5.0 | Bug intake → `Studio/QA/bugs.md`; fixes via `/dev-task BUG-NNN` |
| `qa-pass` | 0.5.0 | Milestone QA pass and sign-off |
| `playtest` | 0.5.0 | Prepare and report playtests |
| `marketability-test` | 0.5.0 | Concept/creative market test plan and report |
| `soft-launch` | 0.5.0 | Soft-launch readiness, plan, KPI reports |
| `launch` | 0.5.0 | Release checklist, store listing, staged rollout |
| `liveops` | 0.5.0 | Weekly live-ops review and event/update planning |
| `ua-creatives` | 0.5.0 | Ad creatives (module `ua_creative_producer`) |
| `localize` | 0.5.0 | Localization pipeline (module `narrative_localization`) |
