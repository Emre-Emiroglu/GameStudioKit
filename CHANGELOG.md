## [Unreleased]

### Added
- **Studio Floor** (*Tools → GameStudioKit → Studio Floor*): live floor plan with one room per department and one desk per agent — who works, on what and for whom, who waits for the Head of Studio, and the latest events. Read-only
- Studio Floor characters, drawn in code (no image files): every agent has its own look, types while it works and raises a hand when it waits for you; whoever delegates or hands back carries the work to the colleague's desk; a gate you approve is celebrated. *Animate* in the toolbar turns the movement off
- Studio Floor chat (off until you turn it on in the *Chat* tab): write to your running Claude Code session from Unity, in general or about the selected desk, and read the conversation, including what you type in Claude Code. Works with the desktop app and the terminal. *Copy* prepares the message for pasting without the chat
- `listen` hook: while the chat is on, waits between turns for a message and wakes the session with it (`asyncRewake`)
- `live-event` hook: appends agent and tool events to `.claude/gamestudiokit/live/events.jsonl` (ignored by git, about 2 MB at most). It records names, file paths, skill names, short descriptions and task IDs, never prompts, file contents, shell commands or tool output
- EditMode tests for the live log, the floor's state rules and the roster

### Changed
- Hooks are registered for 13 events (was 3). Install again with Studio Setup and restart Claude Code to get them. Claude Code older than 2.1.335 does not know `Interrupt`: it shows a settings warning and skips that entry

### Fixed
- Hooks read their input as UTF-8 on Windows, so paths with non-ASCII characters are matched correctly

### Removed
- N/A

## [1.0.0] - 2026-12-16

### Added
- **Studio Dashboard** (*Tools → GameStudioKit → Studio Dashboard*): phase, focus and next step from `active.md`; what waits for the Head of Studio (decisions, tasks in `review` with a copyable "manual test passed" message, blocked tasks, open critical/P0 bugs, staged assets without provenance); milestone progress and tasks; ready tasks; bug and asset counts; key documents and gate records. Read-only — buttons open a document at the task's line or copy a command for Claude Code
- **TaskManagement sync** (optional assembly `GameStudioKit.Editor.TaskManagement`, compiled only when `com.emreemiroglu.taskmanagement` is installed): *Sync Backlog to TaskManagement* mirrors `backlog.md` into the project *Studio Backlog*, one-way (status, priority, category, assignee and description rules in the README)
- Studio document readers (`GameStudioKit.Editor.Documents`: backlog, bugs, asset lists, profile front matter, `active.md`, staging) shared by the dashboard and the sync, with EditMode tests
- CoreGameTemplate ships with GameStudioKit installed
- `.unitypackage` install: the release ships `GameStudioKit-<version>.unitypackage`, which installs into `Assets/GameStudioKit/` with the studio source in `StudioSource/` (Unity does not import folders ending with `~`) and the shell installer in `Installer/`
- `Installer~/build_unitypackage.py` builds that package (stable generated GUIDs, so later versions update the same assets)

### Changed
- `GameStudioKit.Editor` defines `GAMESTUDIOKIT_TASKMANAGEMENT` when TaskManagement is installed (version define)
- Studio Setup finds the package through the Package Manager or, for an `Assets/` copy, through its assembly definition; the version comes from `package.json`
- The shell installer also reads `StudioSource/`

### Fixed
- N/A

### Removed
- N/A

## [0.6.0] - 2026-12-15

### Added
- Studio hooks (`.claude/hooks/gamestudiokit/studio_hooks.py`, Python 3 standard library, fail-safe):
  - **Session start** — profile essentials, `active.md`, tasks waiting in `review`, open critical/P0 bugs and staged assets without provenance are added to the context; suggests `/studio-start` when there is no profile
  - **Protected files** — writes into `Library/PackageCache/` are denied; `ProjectVersion.txt`, secret and signing files, and installer-managed files ask the Head of Studio first
  - **Staging and assets** — a `.meta` rewrite that changes its guid asks first; content outside staging that references staged assets, and staged files without provenance, get a note back to the agent
  - **Document ownership** — a subagent writing a studio document outside its department (or the Head of Studio profile) asks first
- Hook registration merged into `.claude/settings.json`: only GameStudioKit's entries (recognised by their command) are added, replaced or removed; everything else in the file is kept, and an invalid file is reported and left alone
- Option to make the producer the default agent (`"agent": "producer"`, off by default); it is removed again only if GameStudioKit set it (`# default-agent:` in the install manifest)
- Setup window toggles *Register studio hooks* (on) and *Make the producer the default agent* (off); shell installer flags `--no-hooks` and `--default-agent`
- EditMode tests for the JSON reader/writer, the settings merge and the installer's settings step

### Changed
- `InstallOptions` gains `RegisterHooks` and `DefaultAgent` (the three-argument constructor keeps hooks on and the agent off)

### Fixed
- N/A

### Removed
- N/A

## [0.5.1] - 2026-12-15

### Added
- Optional automated testing: `testing` in the Head of Studio profile — `manual` (default: no test code; every task ends with a manual test checklist and is done when the Head of Studio confirms it), `critical` (EditMode tests only for risky pure logic such as save/load, economy formulas and progression rules, or tasks marked `Tests: yes`), `full` (EditMode tests for all logic; PlayMode/integration tests and CI by QA)
- `studio-protocol` section 9 (Testing) as the single source for every agent and workflow; backlog tasks get `Tests:` and `Manual test:` fields; `/studio-start` asks for the testing mode

### Changed
- `/dev-task`: in `manual`/`critical` an approved task waits in `review` until the Head of Studio runs its manual test; tests only as the mode or the task asks; compile is always checked when the Unity CLI is available
- Engineering and QA agents, `/backlog`, `/bug`, `/qa-pass`, TDD, test plan, gate and release templates follow the testing mode; `test-automation-engineer` works only in `critical`/`full` or on request

### Fixed
- N/A

### Removed
- N/A

## [0.5.0] - 2026-12-15

### Added
- QA agents: `qa-lead` (lead; test plan, bug database, milestone QA passes, sign-off), `qa-tester`, `test-automation-engineer`
- Publishing & LiveOps agents: `publishing-lead` (lead; market, KPIs, phase plans, live ops), `monetization-designer`, `analytics-engineer`, `release-manager`
- Optional modules: `ua-creative-producer`, `network-programmer`, `ai-programmer`, Narrative & Localization (`narrative-lead`, `writer`, `localization-specialist`)
- Workflows: `/bug`, `/qa-pass`, `/playtest`, `/marketability-test`, `/soft-launch`, `/launch`, `/liveops`, `/ua-creatives`, `/localize`
- Templates: test plan, bugs, QA pass, playtest, KPIs, analytics, monetization, publishing phase, release checklist, store listing, live ops, UA creatives, story bible, localization
- `Studio/QA/`, `Studio/Publishing/`, `Studio/Narrative/` document skeletons; Head of Studio profile `publishing` block (publisher, stores, SDK per role)

### Changed
- `/dev-task` takes bug IDs (`BUG-NNN`): fix + a regression test that fails before the fix + review, then QA verification; suggests `/qa-pass` after a milestone's last task
- Gates: prototype reviewed by qa-lead (QA pass and playtest required), soft launch and launch by publishing-lead; next steps lead to `/soft-launch`, `/launch`, `/liveops`
- `producer`, `studio-protocol`, `lead-programmer`, `/studio-status`: QA, Publishing and module routing and document ownership

### Fixed
- N/A

### Removed
- N/A

## [0.4.0] - 2026-12-15

### Added
- Art agents: `art-director` (lead; art bible, asset list, art review), `2d-artist`, `3d-artist`, `animator`
- Technical Art agents: `technical-art-lead` (lead; technical section of the art bible, import validation, promotion from staging), `shader-artist`, `vfx-artist`
- Audio agents: `audio-director` (lead; audio bible, audio asset list, review, mixing rules), `sound-designer`, `composer`
- Workflows: `/art-bible`, `/audio-bible`, `/asset-list`, `/generate-asset` (batch, cost estimate, one approval, generation into `Assets/_Studio/Staging/<ID>/`, validation), `/asset-review` (Head of Studio decision, promotion with `.meta` files)
- Providers (`.claude/gamestudiokit/providers/`): capabilities and choice rules, Ludo AI (CLI, MCP fallback), Meshy (hosted MCP + Meshy CLI downloads), ElevenLabs (hosted MCP, REST fallback), Unity AI Generators (hand-off), local
- `providers/local/placeholder.py`: dependency-free placeholders — sprites, icons, spritesheets, tileable textures, OBJ primitives, SFX presets, music loops
- Templates: `art-bible.md`, `audio-bible.md`, `asset-list.md`; knowledge checklist `asset-pipeline.md` (import settings for mobile)
- Rules: generated assets (staging, provenance, approved batches), shaders
- `/studio-start`: provider choice, paid approval mode, budgets per provider and provider setup steps; detection of the Ludo/Meshy CLIs, Python, ffmpeg, npm, glTFast and the staging folder

### Changed
- Head of Studio profile: `generation.paid_approval` (`batch` / `every-call` / `within-budget`) and `budget_per_session` per provider (an older `ask_before_paid_call: true` is read as `batch`)
- `producer`, `studio-protocol`: art and audio workflows and document ownership

### Fixed
- N/A

### Removed
- N/A

## [0.3.0] - 2026-12-15

### Added
- Game Design agents: `game-designer` (lead; GDD, systems table, core loop, game flow, FTUE), `systems-designer`, `level-designer`, `economy-designer`, `ux-designer`
- Engineering agents: `lead-programmer` (lead; TDD, task breakdown, code review of every task), `gameplay-programmer`, `ui-programmer`, `unity-specialist`, `tools-programmer`, `performance-engineer`
- Workflows: `/gdd` (outline → decisions → GDD and system documents), `/tdd` (TDD, budgets, risks, ADRs), `/backlog` (ID'd tasks sized for one session), `/dev-task` (plan → code + EditMode tests → Unity CLI verification → lead review → editor steps and suggested commit message), `/review-code`, `/studio-status`
- Templates: `gdd.md`, `system.md`, `tdd.md`, `backlog.md`, `budgets.md`
- Stack profiles: `core-game-template` (default) and `generic-unity`
- Knowledge checklists distilled from the Head of Studio's notes: principles and architecture, design patterns, CPU and memory, GPU/UI/mobile, Unity runtime and services
- Path-scoped rules (`.claude/rules/gamestudiokit/`): Unity code, editor code, tests, studio documents

### Changed
- `producer`: workflow table and routing to the new workflows
- `/gate-check`: next steps point to `/gdd`, `/tdd`, `/backlog`, `/dev-task`
- `studio-protocol`: document ownership for Design and Technical sub-documents and the backlog
- `CLAUDE.md` / `AGENTS.md` blocks: the studio workflow

### Fixed
- N/A

### Removed
- N/A

## [0.2.0] - 2026-12-15

### Added
- Studio Leadership agents: `producer` (the studio's entry point, run as the main session with `claude --agent producer`; greets with phase, open decisions and next step), `creative-director` (vision, pillars, concept pitches, creative reviews), `technical-director` (stack profile, ADRs, budgets, risks, feasibility, technical reviews)
- `studio-protocol` skill, preloaded into every agent: Head of Studio authority, approval policy, delegation brief, hand-back report, rigor levels, document ownership, session state, missing agents
- `/studio-start`: inspects the repository (`scripts/detect-project.sh`: Unity projects, stack packages, platforms, generation providers, studio documents), asks only what it cannot detect, writes the Head of Studio profile and `active.md` after approval
- `/brainstorm`: three concept pitches from the creative-director, feasibility from the technical-director, the Head of Studio's choice, `Studio/Design/concept.md`
- `/gate-check`: rigor-dependent reviewers in parallel, gate review record in `Studio/Production/gates/`, Head of Studio decision
- Templates: `concept.md`, `adr.md`, `gate-review.md` (criteria for every gate)
- Head of Studio profile: `document_language` and `project` (`state`, `unity_project`, `unity_version`)

### Changed
- `CLAUDE.md` block: how to start the studio (`claude --agent producer`) and the protocol skill

### Fixed
- N/A

### Removed
- N/A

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
