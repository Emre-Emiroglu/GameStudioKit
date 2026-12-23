# GameStudioKit — Studio Design (decision log)

Living document. Records the decisions taken while designing the package, in the order they were
taken. Status: **draft, Q&A in progress**.

## 1. Purpose

GameStudioKit is a Unity package (`com.emreemiroglu.gamestudiokit`) that installs an agent-based
game studio into a Unity project: departments of AI agents, workflow skills, rules, document
templates and asset-generation adapters. It can be used in any Unity project and is a dependency of
[CoreGameTemplate](https://github.com/Emre-Emiroglu/CoreGameTemplate).

The studio follows the industry flow the Head of Studio already uses:
**Concept → GDD → TDD → TODO/backlog → development loop → playtest → soft launch → launch → live ops.**

## 2. Principles

1. **Fewer, sharper agents.** Each agent owns one domain; descriptions must not overlap.
2. **Agents are roles; knowledge lives in skills.** Stack rules (VContainer, SignalBus,
   ModelViewMediatorController, …) come from the package skills an agent loads, so a stack profile
   can change without rewriting agents.
3. **Three tiers.** Directors decide, leads plan and split work, specialists execute. Disagreements
   escalate one tier up; unresolved ones go to the Head of Studio.
4. **Every department has a lead and at least two specialists.**
5. **The Head of Studio is the user.** Not an agent. Final say on gates, unresolved conflicts,
   paid generation budget, commits and pushes.
6. **Provider-agnostic asset generation** with a free local fallback, so the studio works without
   any paid account.

## 3. Roster (31 core agents + optional modules)

### 0 · Studio Leadership — lead: **Head of Studio (the user)**
| Agent | Owns |
|---|---|
| `creative-director` | Vision, pillars, final word on design conflicts, GDD approval proposal |
| `technical-director` | Architecture, stack profile, TDD owner, final word on technical conflicts |
| `producer` | The Head of Studio's right hand and the studio's entry point: routes requests to departments, scope, backlog, sprints, gates, session state, change propagation |

### 1 · Game Design — lead: `game-designer`
| Agent | Owns |
|---|---|
| `game-designer` (lead) | GDD, core loop, mechanics, player experience |
| `systems-designer` | Progression, formulas, data tables, balance |
| `level-designer` | Level/content flow, difficulty curve |
| `economy-designer` | Currencies, sources/sinks, reward pacing |
| `ux-designer` | FTUE/onboarding, tutorial, UI flows, mobile ergonomics |

### 2 · Engineering — lead: `lead-programmer`
| Agent | Owns |
|---|---|
| `lead-programmer` (lead) | Tasks from the TDD, code standards, code review |
| `gameplay-programmer` | Mechanics (scopes, signals, MVMC layers) |
| `ui-programmer` | Panels, HUD, uGUI optimisation |
| `unity-specialist` | Engine authority: lifecycle, Domain Reload, asmdef, Addressables, Input System, URP, build settings |
| `tools-programmer` | Editor tools, generators, validators, pipeline automation |
| `performance-engineer` | CPU/GPU/memory profiling, mobile budgets |

### 3 · Art (generates assets) — lead: `art-director`
| Agent | Owns |
|---|---|
| `art-director` (lead) | Art bible, style, references, asset list and specs, picks among variations |
| `2d-artist` | Sprites, icons, UI art, backgrounds, spritesheets |
| `3d-artist` | Models (GLB/FBX), textures, materials |
| `animator` | Sprite and 3D animation clips, Animator setup |

### 4 · Technical Art — lead: `technical-art-lead`
| Agent | Owns |
|---|---|
| `technical-art-lead` (lead) | Asset pipeline, import settings, atlases, compression, budget validation of generated assets |
| `shader-artist` | URP, Shader Graph, HLSL |
| `vfx-artist` | Particles, VFX Graph, game feel / juice |

### 5 · Audio (generates assets) — lead: `audio-director`
| Agent | Owns |
|---|---|
| `audio-director` (lead) | Audio direction, AudioMixer, integration |
| `sound-designer` | Generates SFX |
| `composer` | Generates music |

### 6 · QA — lead: `qa-lead`
| Agent | Owns |
|---|---|
| `qa-lead` (lead) | Test strategy, acceptance criteria, release sign-off proposal |
| `qa-tester` | Playtests, bug reproduction, manual test plans |
| `test-automation-engineer` | EditMode/PlayMode tests, CI |

### 7 · Publishing & LiveOps — lead: `publishing-lead`
| Agent | Owns |
|---|---|
| `publishing-lead` (lead) | Market/competitor analysis, publisher KPIs (CPI, D1/D7, playtime), marketability test plan |
| `monetization-designer` | Ads (rewarded/interstitial), IAP, SDK integration plan |
| `analytics-engineer` | Event taxonomy, funnels, analytics SDKs, remote config |
| `release-manager` | Builds, versioning, store listing, ATT/GDPR/privacy, soft launch & launch checklists |

### Optional modules (off by default)
- Publishing: `ua-creative-producer` (CPI test creatives, store visuals; uses the art generation pipeline)
- Engineering: `network-programmer`, `ai-programmer`
- **Narrative & Localization** department: `narrative-lead` (lead), `writer`, `localization-specialist`

## 4. Pipeline and gates

```
Concept    /brainstorm   creative-director + game-designer + publishing-lead (market check)
GDD        /gdd          game-designer leads; systems/level/economy/ux contribute
TDD        /tdd          technical-director + lead-programmer + unity-specialist + performance-engineer
TODO       /backlog      producer splits into epics/tasks; qa-lead writes acceptance criteria
Develop    /dev-task     lead-programmer assigns → programmer implements → test-automation/qa test → lead reviews
Test       /playtest, /marketability-test
Release    /soft-launch, /launch, /liveops
```
Gates: Concept, GDD, TDD, Prototype, Soft Launch, Launch. Directors and the producer propose; the
Head of Studio approves. Rigor (`minimal` / `standard` / `full`) sets how strict the gates are.

## 5. Asset generation

- An `asset-generation` skill with provider adapters; agents never hard-code a vendor.
- First-release adapters: **Unity AI Generators**, **Ludo AI (MCP)**, **Meshy (MCP)**,
  **ElevenLabs (MCP)**, plus a **local fallback** (placeholder sprites, procedural meshes,
  procedural SFX) that needs no account.
- Flow: lead writes the spec (size, style, palette, poly budget, duration) → specialist generates
  N variations into a staging folder → technical-art-lead validates and imports → lead picks →
  Head of Studio approves → asset moves under `Assets/`.
- Every generated asset gets a provenance record (prompt, provider, model, date, licence).
- Paid calls need budget approval from the Head of Studio profile limits.
- Art style rules exist for both **2D and 3D**; the Head of Studio profile selects which applies.

## 6. Head of Studio profile

A project-level file the studio reads first: conversation language, stack profile, rigor, approval
policy, generation budget limits, target platforms, art style (2D/3D). The first-run setup fills it.

## 7. Package decisions

| Topic | Decision |
|---|---|
| Agent clients | Claude Code (agents, skills, hooks, rules) + an `.agents/skills` mirror and an `AGENTS.md` so other clients can use the skills |
| First release scope | AI content + an Editor installer/updater menu. Studio dashboard window and TaskManagement integration move to phase 2 |
| Stack | Profiles. Default: CoreGameTemplate stack (VContainer, SignalBus, ModelViewMediatorController, PersistentData, Pool, UniTask, PrimeTween). Also a plain "Generic Unity" profile |
| Language | Agent, skill and rule files in English; agents talk to the Head of Studio in the profile language |
| Studio documents | `Studio/` at the repository root: `Design/` (GDD), `Technical/` (TDD), `Production/` (backlog, sprints, `active.md`), `Art/` and `Audio/` (specs, provenance), `head-of-studio` profile |

## 8. Package layout and installer (0.1.0)

```
Editor/                 GameStudioKit.Editor (Editor-only): Installation/ (Unity-free installer core), Windows/
Studio~/                agents, skills, rules, hooks, library (templates, knowledge, profiles/stacks, providers),
                        seed (Studio/ skeleton), blocks (CLAUDE.md, AGENTS.md)
Installer~/             install-studio.sh: same installer for shells, same manifest
Skills~/                unity-game-studio-kit: the package's own agent skill
Tests/EditMode/         installer tests
Documentation~/         this decision log
```

- The studio is installed into the **repository root** (nearest folder with `.git` above the Unity
  project), because Claude Code reads `.claude/` and `CLAUDE.md` where it starts.
- **Managed** files are tracked in `.claude/gamestudiokit/install-manifest.txt` (`sha256sum` format, shared
  by the C# and shell installers). Files the user modified or deleted are kept; files no longer shipped are
  removed only while unmodified; a same-named file the user owns is never replaced.
- **Seed** files (`Studio/`) are written once. **Blocks** replace only the marked part of `CLAUDE.md` /
  `AGENTS.md`.
- **Package skill sync** copies every package's `Skills~/<skill>` into `.claude/skills` (and
  `.agents/skills`), never replacing a user-made skill folder.
- Hook registration in `.claude/settings.json` is merged from `Studio~/settings/hooks.json` (0.6.0, section 14).

## 9. Leadership and agent conventions (0.2.0)

| Topic | Decision |
|---|---|
| Entry point | The main session runs **as** `producer` (`claude --agent producer`): subagents cannot ask the user questions, so the agent that talks to the Head of Studio must be the main thread. A plain session still works: it delegates to `producer` and relays questions. Making it the default (`"agent": "producer"` in `.claude/settings.json`) is an install option since 0.6.0, off by default |
| Memory | Studio documents only (`Studio/`, `active.md`); agent `memory:` stays off so no hidden state contradicts the documents |
| Model | Every agent uses `model: inherit`; the Head of Studio picks cost and quality with the session model |
| `/studio-start` | Detect first (`detect-project.sh` prints observations, never verdicts), then at most three rounds of multiple-choice questions, a confirmation table, and only then the writes |
| Shared protocol | `studio-protocol` skill (not user-invocable) preloaded into every agent via `skills:` — one source for authority, approvals, briefs, hand-back report, rigor, ownership, session state |
| Approvals | Decisions are collected by the main session **before** delegating; a subagent writes only the paths its brief names; gates, commits and pushes always need the Head of Studio |
| Hand-back | Every agent ends with Summary / Files written / Decisions for the Head of Studio / Risks and open issues / Next step |
| Directors | Do not spawn other agents and do not write code; directors review with PASS / CONCERNS / FAIL. The producer routes to department **leads** only |
| Rigor | `minimal`: owner-reviewer, short documents; `standard`: both directors, all required sections; `full`: directors + leads, every section |

## 10. Design and engineering conventions (0.3.0)

| Topic | Decision |
|---|---|
| GDD | `Studio/Design/gdd.md` plus one document per system in `Studio/Design/systems/<system>.md` (IDs `SYS-NN`). At `minimal` rigor only complex systems get their own document; simple ones stay inline. Levels, economy and UX have their own documents owned by their specialists |
| Outline first | `/gdd`, `/tdd`, `/backlog` and `/dev-task` first ask the owning lead for an outline/plan **without writing**, put the decisions to the Head of Studio, then delegate the write with the approved file list |
| Backlog | One `Studio/Production/backlog.md` (producer) with ID'd tasks per area prefix (`CORE-03`): owner, size S/M, dependencies, GDD/TDD refs, goal, acceptance criteria, status, log. IDs are never reused or renumbered. One task = one `/dev-task` session |
| Done | Code + EditMode tests + lead-programmer review. Programmers write the tests until the QA department exists. Compile and tests run with the Unity CLI when available, otherwise the task says **not verified**. Every task ends with editor steps and a suggested commit message; commits only on the Head of Studio's instruction |
| Leads delegate | `game-designer` and `lead-programmer` have the `Agent` tool and brief their specialists (subagents may nest); specialists do not spawn agents. Without permission to delegate, the lead does the work in the specialists' formats |
| Code review skill | Named `/review-code`, because Claude Code ships a built-in `/code-review` |
| Stack profiles | `core-game-template` summarises the CoreGameTemplate rules and defers to the project's own `core-game-template` skill when present; `generic-unity` discovers the project's conventions first and records them in the TDD |
| Knowledge | Checklists distilled in English from the Head of Studio's own notes and optimisation slides (concepts, no quotations); books in the source material are used for concepts only |
| Rules | `.claude/rules/gamestudiokit/*.md` with `paths:` front matter; they load only when a matching file is read or edited (and also in subagents). Globs start with `**/` because the Unity project may be a subfolder |

## 11. Art, technical art and audio conventions (0.4.0)

| Topic | Decision |
|---|---|
| Staging | Generated files go to `<unity_project>/Assets/_Studio/Staging/<ASSET-ID>/`; the technical-art-lead validates them; the Head of Studio approves in `/asset-review`; approved files are moved with their `.meta` to the final folder. Nothing references staging |
| Planning documents | `Studio/Art/art-bible.md` (technical section by technical-art-lead), `Studio/Audio/audio-bible.md`, and ID'd asset lists (`ART-NNN`, `SFX-NNN`, `MUS-NNN`, `VO-NNN`) holding spec, final path, provider, prompt, acceptance, status, provenance and review |
| Providers | Use what each provider recommends (Dec 2026 research): **Ludo** — its CLI (files on disk, Unity `.meta`/`.anim` for spritesheets, `--dry-run` costs, `--max-credits` guard), MCP as fallback; **Meshy** — hosted MCP `https://mcp.meshy.ai/mcp` (the local npm MCP stops on 2027-03-15) and the Meshy CLI for downloads; **ElevenLabs** — hosted MCP `https://api.elevenlabs.io/v1/mcp` (the local server was archived in Aug 2026), REST with `ELEVENLABS_API_KEY` as fallback; **Unity AI Generators** — a hand-off (agent prepares, Head of Studio generates in the Editor), automated only if the Unity CLI exposes a command |
| Keys | Never in the repository: `.mcp.json` gets server URLs only (added by `/studio-start` with approval); OAuth through `/mcp`; keys in environment variables |
| Paid generation | Batches with an estimated cost and one approval (`paid_approval: batch`, alternatives `every-call`, `within-budget`); per-provider `budget_per_session`; exceeding it stops and asks |
| Local fallback | `placeholder.py` (Python standard library): readable placeholders in the bible's palette so a prototype stays playable; status `placeholder`; a later approved asset replaces the file in place so references survive |
| Tools | Generating specialists inherit all tools (MCP tools included) but not `Agent`; leads inherit all tools and brief their specialists |
| Originality | Prompts never name living artists, franchises, brands, trademarks or real games; provenance records the licence note per provider plan |

## 12. QA, publishing and module conventions (0.5.0)

| Topic | Decision |
|---|---|
| Quality levels | Task: done = code + EditMode tests + lead-programmer review (unchanged); programmers keep writing EditMode tests. Milestone: `/qa-pass` by qa-lead — automated suites, acceptance and regression checks, device checklists run by the Head of Studio, verdict SIGN-OFF / WITH KNOWN ISSUES / NO SIGN-OFF. test-automation-engineer owns PlayMode/integration tests and CI |
| Bugs | `Studio/QA/bugs.md` with `BUG-NNN` IDs (severity critical/major/minor/trivial, priority P0–P2); fixed through `/dev-task BUG-NNN` with a regression test that fails before the fix; verified by qa-tester |
| Device truth | Agents never claim device, feel, visual or audio checks they could not observe; those are checklists the Head of Studio runs |
| SDKs | SDK-independent: interfaces (analytics, ads, IAP, remote config, crash) with adapters for the SDKs chosen in the profile's `publishing.sdks`; consent before tracking |
| KPI targets | Set by the Head of Studio or the publisher; agents propose with reasoning and never present benchmarks as facts; data comes from the Head of Studio (agents do not log into dashboards) |
| Store and money | Accounts, submissions, signing secrets, campaigns and rollout steps are the Head of Studio's; agents prepare checklists, listings and plans |
| Modules | All four ship in 0.5.0, off by default; module workflows (`/ua-creatives`, `/localize`) refuse politely when the module is off. UA media lives outside `Assets/` (e.g. `Marketing/Creatives/<UA-ID>/`) |
| Gates | prototype: qa-lead + directors, needs a QA pass and a playtest report; soft-launch: publishing-lead + directors; launch: publishing-lead + qa-lead + directors |

## 13. Optional testing (0.5.1)

Automated tests are not common in game development and writing them costs tokens and time, so the Head
of Studio chooses per project. This supersedes the "Done" rows of §10 and §12.

| Topic | Decision |
|---|---|
| Profile key | `testing: manual \| critical \| full`, default `manual`; asked by `/studio-start` |
| `manual` | No test code or test assemblies unless the Head of Studio asks. Every task ends with a manual test checklist (3–8 steps from a stated start state, each with the expected result). Code + lead review (+ compile when the Unity CLI exists) → `review`; **`done` after the Head of Studio runs the checklist and confirms** |
| `critical` | As `manual`, plus EditMode tests only for risky pure logic: save/load and data migration, currency/economy formulas, progression/unlock rules, or tasks marked `Tests: yes` |
| `full` | The 0.3.0 behaviour: EditMode tests for all logic, done = code + passing tests + review; QA adds PlayMode/integration tests and CI |
| Per-task override | Backlog field `Tests: per profile \| yes \| no`, set in `/dev-task`'s plan with the Head of Studio's approval |
| Bugs | Fixed when the reproduction steps no longer reproduce; regression tests only as the mode requires |
| QA | `/qa-pass` uses manual checklists in `manual`; `test-automation-engineer` is briefed only in `critical`/`full` or on request |
| Source of truth | `studio-protocol` section 9; all agents and workflows refer to it |

## 14. Hooks and settings (0.6.0)

| Topic | Decision |
|---|---|
| Hooks | Four, in one script `studio_hooks.py` with subcommands: **session start** (SessionStart, every source) adds the studio state to the context; **protected files** and **document ownership** (PreToolUse on Write/Edit/MultiEdit/NotebookEdit) answer `deny` for `Library/PackageCache/` and `ask` for `ProjectVersion.txt`, secret/signing files, installer-managed files, `.meta` guid changes and a subagent writing outside its department; **staging/assets** (PostToolUse) adds `additionalContext` when content outside staging references staged assets or a staged file has no provenance |
| Language | Python 3, standard library only (the local placeholder generator already needs it). The command finds `python3` or `python` and ends with `\|\| true`; any error exits 0 with no output, so a missing Python or a broken hook never blocks a session |
| Ownership scope | Checked only for subagent calls (`agent_id` present): the main session (the producer, talking to the Head of Studio) writes after approval anyway. Unknown agents (built-ins, other packages) are not checked. A violation asks, it does not deny |
| Registration | `Studio~/settings/hooks.json` is merged into `.claude/settings.json` by both installers with the same rules and byte-identical output: handlers whose command contains `gamestudiokit/studio_hooks.py` are removed, emptied groups/events dropped, the shipped groups appended; key order and number text are kept; invalid JSON is reported and left untouched. No Newtonsoft dependency (`SimpleJson`) |
| Default agent | Option, off by default. Sets `"agent": "producer"` only when no agent is set; recorded as `# default-agent: producer` in the install manifest, so unticking removes it only when GameStudioKit added it |
| Not verified yet | Runs inside a real Claude Code session (formats checked against the hooks reference); Windows without Git Bash (hooks then run in PowerShell and fail silently) |

## 15. Dashboard, TaskManagement and CoreGameTemplate (1.0.0)

| Topic | Decision |
|---|---|
| Dashboard | IMGUI window, read-only plus shortcuts: it opens documents at a line and copies commands; every change is made by the studio in Claude Code, so the documents keep one writer and the approvals stay in the conversation. Refreshes on focus |
| Waiting for you | Open decisions from `active.md`, tasks in `review` (copy "Manual test of ID passed — set it to done."), blocked tasks, open critical/P0 bugs, staged assets without provenance |
| TaskManagement | One-way sync `backlog.md` → project *Studio Backlog* (backlog = single source of truth). Status todo→ToDo, in-progress/review/blocked→InProgress, done→Done, cut→removed; priority review/blocked→High, current milestone→Normal, others→Low; matched by asset name = task ID; assets with non-ID names are never touched |
| Optional dependency | UPM `dependencies` cannot point at git URLs, and TaskManagement is optional: the sync lives in its own asmdef with a version define and define constraint, so it compiles only when the package is present. A `.unitypackage` copy of TaskManagement is not detected |
| Readers | `GameStudioKit.Editor.Documents` parses the templates leniently (unknown text is skipped); Unity-free and tested like the installer |
| CoreGameTemplate | Depends on GameStudioKit through the git URL and ships with the studio installed at its repository root (`.claude/`, `.agents/`, `Studio/` seed with the Unity project prefilled, hooks registered, producer not the default agent). Its own skills in `core-game-template/.claude/skills` are untouched |
| Release | Branch `claude/happy-brown-kjwnoo`; the Head of Studio merges to `main`, tags `GameStudioKit-1.0.0` and publishes the release |

## 16. `.unitypackage` distribution (1.0.0)

| Topic | Decision |
|---|---|
| Layout | Installs into `Assets/GameStudioKit/`; `Studio~` → `StudioSource/`, `Installer~/install-studio.sh` → `Installer/`; Tests, Documentation and the package skill are left out |
| Finding the source | Studio Setup asks the Package Manager first, then `CompilationPipeline` for the `GameStudioKit.Editor` asmdef path; `StudioLayout.FindSourceRoot` accepts `Studio~` or `StudioSource`. `.meta` files in the source are never installed |
| GUIDs | Existing `.meta` files are kept; generated ones use an MD5 of the target path, so every build gives the same GUIDs and an update overwrites in place |
| Build | `python3 Installer~/build_unitypackage.py <output-folder>`, attached to the GitHub release by the Head of Studio |

## 17. Studio Floor (unreleased)

| Topic | Decision |
|---|---|
| Scope | First step of the virtual studio: a read-only live floor plan in the Editor. The chat is the last step |
| Characters | 16×20 pixel sprites drawn in code: no image files, licences or import settings, and the same in the `.unitypackage`. Look from a hash of the agent name, shirt from the department, tie for the lead |
| Walking | Acts out hand-offs: delegator → specialist, and back at hand-back. Only hand-offs younger than 10 s, at most three queued per agent. Paths use aisles, doors and corridors |
| Celebration | A gate record whose first line under *Head of Studio decision* starts with "Approved"; gates that passed before the window opened are not celebrated |
| Cost | 30 fps only while somebody walks or celebrates, about 10 fps while anyone is active, twice a second otherwise; *Animate* off removes the movement |
| Data | The `live-event` hook command appends one JSON line per event; the window polls the file twice a second. No server, no tokens. Hooks run `async`, except the turn and session ends, which `claude -p` would otherwise cancel |
| Log | `.claude/gamestudiokit/live/`, with its own `.gitignore`; a lock file keeps parallel hooks from overwriting each other; rotated at 1 MB, one old file kept |
| Privacy | File paths, skill names, tool-call descriptions and ID-like words from briefs. Never prompts, contents, commands or output |
| Order | Async events can arrive out of order: late events never wake a finished agent or ended session, and a permission prompt ignores tool starts within 1.5 s |
| Assignments | `SubagentStart` has no brief, so it is matched to the caller's `Agent` call by agent name, oldest first. Two simultaneous delegations to the same agent can swap |
| Ageing | Working becomes idle after 30 minutes without any event in the session; sessions leave after 8 hours |
| Chat transport | A `Stop` hook with `asyncRewake` waits for a file in the session's inbox and wakes the session with exit code 2. Chosen over starting `claude -p` from Unity (needs the CLI, has no permission prompts, a second session) and channels (research preview, needs a development flag). It reaches the session the Head of Studio already has open, in the desktop app too |
| Chat safety | Off by default, per computer. The session is told that the message came through a file, so approvals, paid generation, commits, pushes and deletions are confirmed in Claude Code |
| Chat log | Both sides of the main session, only while the chat is on. `UserPromptSubmit` does not say who wrote a prompt, so automated ones are recognised by their wrapper tags; a scheduled prompt without one shows up as "you". Pasted text is left out |
| Chat limits | Delivered between turns only; one listener per session, replaced at every turn end, gone after 4 hours. If Claude Code is killed without `SessionEnd`, its listener can linger that long and take a message nobody answers |
| Not verified yet | A real Claude Code session, including the wake-up (payloads and exit codes follow the hooks reference) |

## 18. Open questions

- After 1.0.0: findings from real Claude Code sessions on CoreGameTemplate (see ROADMAP).
