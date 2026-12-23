# GameStudioKit
GameStudioKit is a Unity package that installs an agent-based AI game studio into your project. You are the
**Head of Studio**; under you, departments of Claude Code agents (design, engineering, art, technical art,
audio, QA, publishing) take a game from concept through GDD, TDD and backlog to development, asset
generation, soft launch and live ops — the way a real studio does, with your approval at every gate.

> **Status: 1.0.0.** All eight departments (31 core agents) and the four optional modules (6 agents), from
> concept to live ops, with hooks, a Studio Dashboard and TaskManagement sync. Used by
> [CoreGameTemplate](https://github.com/Emre-Emiroglu/CoreGameTemplate). Later work: [ROADMAP.md](ROADMAP.md).

## Features
* **Studio hierarchy**: 8 departments, 31 core agents, each department with a lead and at least two
  specialists; optional modules (UA creatives, network, AI, narrative & localization).
* **You are the Head of Studio**: gates, unresolved conflicts, paid asset generation, commits and pushes are
  always yours. Your profile (`Studio/head-of-studio.md`) sets language, stack, rigor, art style and budgets.
* **Testing is your choice**: `testing: manual` (default — no test code, every task ends with a manual test
  checklist and is done when you confirm it), `critical` (tests only for risky logic such as saves and
  economy) or `full` (tests for all logic, PlayMode and CI by QA).
* **Industry pipeline**: Concept → GDD → TDD → backlog → development loop → playtest → soft launch → launch → live ops.
* **Stack profiles**: default profile for the [CoreGameTemplate](https://github.com/Emre-Emiroglu/CoreGameTemplate)
  stack (VContainer, SignalBus, ModelViewMediatorController, PersistentData, Pool, UniTask, PrimeTween) and a
  generic Unity profile.
* **Asset generation**: Ludo AI (CLI), Meshy (hosted MCP), ElevenLabs (hosted MCP) and a Unity AI Generators
  hand-off, plus free local placeholders (Python, no dependencies). Batches with cost estimates and one
  approval, a per-provider credit budget, a staging folder, import validation and a provenance record for
  every generated asset.
* **Hooks** (Python 3, optional): every session starts with the studio's state (profile, `active.md`, tasks
  waiting for your check, critical bugs, staged assets without provenance); writes to the package cache are
  blocked, and protected files, `.meta` GUID changes and studio documents outside an agent's department ask
  you first. Registered in `.claude/settings.json` next to your own settings.
* **Studio Floor** (*Tools → GameStudioKit → Studio Floor*): a live floor plan of the departments — which agent
  works, on what, and who waits for your permission or answer.
* **Studio Dashboard** (*Tools → GameStudioKit → Studio Dashboard*): phase and next step, what waits for
  you (tasks to check, blocked tasks, urgent bugs, staged assets), milestone progress, ready tasks, bugs,
  assets and documents — read from `Studio/`, with buttons that open a document at the right line or copy
  the command to paste into Claude Code. It never writes studio documents.
* **TaskManagement sync** (optional): with [TaskManagement](https://github.com/Emre-Emiroglu/TaskManagement)
  installed, *Tools → GameStudioKit → Sync Backlog to TaskManagement* writes the backlog into the project
  *Studio Backlog* (one-way; the backlog stays the source of truth).
* **Safe installer**: tracks every installed file in a manifest; updates never overwrite files you modified,
  and `CLAUDE.md` / `AGENTS.md` only get a marked block.
* **Other agent clients**: skills mirrored into `.agents/skills` and an `AGENTS.md` block (optional).
* **AI Agent Skill**: `Skills~/unity-game-studio-kit` teaches AI assistants how to install, update and
  troubleshoot the studio.

## Getting Started
Install via UPM with git URL

`https://github.com/Emre-Emiroglu/GameStudioKit.git`

To install a specific version, append its tag, e.g. `https://github.com/Emre-Emiroglu/GameStudioKit.git#GameStudioKit-1.0.0`.

Or download `GameStudioKit-<version>.unitypackage` from the [Releases](https://github.com/Emre-Emiroglu/GameStudioKit/releases)
page and import it via *Assets → Import Package → Custom Package…*. It installs into `Assets/GameStudioKit/`; the
studio files the installer copies are in `StudioSource/` there, because Unity does not import folders ending with `~`.
The package's own agent skill (`Skills~/unity-game-studio-kit`) is not included; copy it from this repository if you
want it. To update, import the newer `.unitypackage` over it and run *Studio Setup* again.

Requirements: Unity 6000.2 or newer, [Claude Code](https://code.claude.com/docs) for the agents.

## Usage
1. Open *Tools → GameStudioKit → Studio Setup*.
2. Check the **Repository root**. The studio is installed where Claude Code starts — the repository root —
   even when the Unity project lives in a sub-folder (as in CoreGameTemplate). Change it if needed.
3. Choose whether to mirror skills for other agent clients (`.agents/skills`, `AGENTS.md`).
4. Review the preview and press **Install / Update Studio**.
5. Optionally press **Sync Package Skills** to copy the agent skills shipped by your packages
   (`Skills~/` folders, e.g. every `com.emreemiroglu.*` package) into `.claude/skills`.
6. Start the studio from the repository root with `claude --agent producer` and run `/studio-start`.
7. Follow progress in *Tools → GameStudioKit → Studio Dashboard*.

### Studio Floor
Every agent has a desk in its department's room. A blue bubble with dots means it is working, an amber `!` and a
raised hand mean it waits for you, no bubble means idle, and an empty desk is an optional module that is off. An
agent that delegates or hands back walks to its colleague with the papers, and a gate you approve is celebrated.
*Animate* in the toolbar turns the movement off. Click a desk for its activity, assignment and backlog task. Sessions
and agents that are not part of the studio appear in *Guests*.

**Chat** tab: select a desk, write, and *Copy* the message for Claude Code, or *Turn on chat* to send it straight to
your running session (desktop app or terminal). After each turn the session waits for your messages for up to four
hours; during a turn they wait until it ends. After turning the chat on, write once in Claude Code to connect.
Messages go to the session you talk to, not to the agent itself: the producer decides who works on them. Permission
prompts, gate approvals, paid generation, commits and pushes are still confirmed in Claude Code. While the chat is on,
the conversation is also kept in `.claude/gamestudiokit/live/chat.jsonl` (ignored by git): what you write in Unity
and in Claude Code, and the last answer of each turn. Pasted text is replaced by `[pasted text]`. The window shows
the latest 40 messages of the session.

The window reads `.claude/gamestudiokit/live/events.jsonl`, which the studio hooks write (Python 3 needed). The log
stays on your machine and is ignored by git; the event log holds file paths and short descriptions, never prompts,
file contents, shell commands or tool output. After updating GameStudioKit, install again with *Studio Setup* and restart
Claude Code. The floor shows sessions started in this repository folder; sessions in a git worktree log there.

### Studio Dashboard and TaskManagement
The dashboard reads `Studio/` whenever it gets focus. **Open** opens a document at the task's or bug's line
in your code editor; **Copy** puts a command (`/dev-task CORE-03`, `/asset-review`, or *"Manual test of
CORE-02 passed — set it to done."* for a task waiting in `review`) on the clipboard for the producer
session. Changes are always made by the studio in Claude Code, never by the window.

With the TaskManagement package installed (detected through the package, not a `.unitypackage` copy), the
dashboard's *Sync to TaskManagement* button (or the menu item) mirrors the backlog into the project *Studio
Backlog*: one task asset per backlog task (asset name = task ID, title `ID title`, category = milestone,
assignee = owner agent, description = goal, refs, acceptance criteria and dependencies). Status: todo →
ToDo; in-progress, review, blocked → InProgress; done → Done; cut tasks are removed. Priority: review and
blocked → High, the current milestone → Normal, others → Low. Edits made to synced tasks in the
TaskManagement window are replaced by the next sync; tasks you add there yourself (names that are not task
IDs) are left alone.

### Studio workflow
Run these in the producer session; each one asks you before it writes:

| Step | Command | Output |
|---|---|---|
| Set up | `/studio-start` | `Studio/head-of-studio.md` (language, stack profile, rigor, approvals) |
| Concept | `/brainstorm` | `Studio/Design/concept.md` |
| Design | `/gdd` | `Studio/Design/gdd.md`, `systems/`, `levels/`, `economy.md`, `ux.md` |
| Technical design | `/tdd` | `Studio/Technical/tdd.md`, `budgets.md`, `risks.md`, `adr/` |
| Plan | `/backlog` | `Studio/Production/backlog.md` with ID'd tasks (e.g. `CORE-03`) |
| Build | `/dev-task <ID>` | Code reviewed by the lead programmer and compiled with the Unity CLI when available; tests as your testing mode says; ends with a manual test checklist, editor steps and a suggested commit message |
| Review | `/review-code` | Studio code review of a task, branch or the working tree |
| Status | `/studio-status` | Phase, gates, backlog progress, open decisions |
| Gate | `/gate-check <gate>` | Reviewer verdicts and your decision in `Studio/Production/gates/` |
| Art / audio direction | `/art-bible`, `/audio-bible` | `Studio/Art/art-bible.md`, `Studio/Audio/audio-bible.md` |
| Asset planning | `/asset-list` | ID'd asset lists (`ART-012`, `SFX-004`) with specs and prompts |
| Generate | `/generate-asset` | Assets in `Assets/_Studio/Staging/<ID>/` after one cost approval per batch |
| Approve | `/asset-review` | Approved assets promoted to their final folders with their `.meta` files |
| Bugs | `/bug`, `/dev-task BUG-007` | `Studio/QA/bugs.md`; fix + regression test + review, verified by QA |
| Milestone QA | `/qa-pass` | Automated suites, acceptance/regression checks, device checklist, sign-off |
| Playtest | `/playtest` | Script and observation sheet; findings and decisions from your notes |
| Market test | `/marketability-test` | Creative/CPI test plan, results and continue/iterate/stop |
| Soft launch | `/soft-launch` | Analytics, monetization, release plan (SDK-independent interfaces), KPI reports |
| Launch | `/launch` | Release checklist, store listing, staged rollout with halt/rollback |
| Live ops | `/liveops` | Weekly KPI review, events, updates, A/B tests |
| Modules | `/ua-creatives`, `/localize` | Ad creatives; localization pipeline |

Generation providers are set up by you (accounts, plans and keys are never stored in the repository):
`/studio-start` shows the steps — Ludo's CLI (`npm install -g @ludoai/cli`, `ludo login`), Meshy's and
ElevenLabs' hosted MCP servers (`claude mcp add --transport http …`, sign in with `/mcp`) and the Unity AI
Generators package. Without any of them the studio makes placeholders locally.

Without the Unity Editor, run the same installer from a shell (bash 3.2+, Git Bash on Windows; in an `Assets/`
copy the script is `Assets/GameStudioKit/Installer/install-studio.sh`):

```bash
bash <path-to-package>/Installer~/install-studio.sh --dry-run
bash <path-to-package>/Installer~/install-studio.sh --sync-package-skills <unity-project-folder>
```

### What gets installed
| Package folder | Repository | Updates |
|---|---|---|
| `Studio~/agents` | `.claude/agents/` | managed |
| `Studio~/skills` | `.claude/skills/` (+ `.agents/skills/`) | managed |
| `Studio~/rules`, `Studio~/hooks` | `.claude/rules/`, `.claude/hooks/` | managed |
| `Studio~/library` | `.claude/gamestudiokit/` | managed |
| `Studio~/seed` | `Studio/` | created once, never updated |
| `Studio~/blocks` | block in `CLAUDE.md` / `AGENTS.md` | only the block is replaced |
| `Studio~/settings/hooks.json` | hook entries in `.claude/settings.json` | only GameStudioKit's entries are replaced |

**Managed** files are recorded with their hash in `.claude/gamestudiokit/install-manifest.txt`. On update a
file is replaced only if you have not modified it; files you modified or deleted are kept (unless you tick
*Overwrite files I modified or deleted*), and files the package no longer ships are removed only while unmodified.

**Settings**: *Register studio hooks* (on by default; `--no-hooks` in the shell installer) merges the hook
entries into `.claude/settings.json` — hook entries whose command contains `gamestudiokit/studio_hooks.py`
are GameStudioKit's, everything else stays as you wrote it. The hooks need Python 3 (`python3` or `python`
on the PATH); without it they do nothing. *Make the producer the default agent* (off by default;
`--default-agent`) adds `"agent": "producer"` so a plain `claude` starts as the producer; it is never set
over an agent you chose, and unticking it removes it only if GameStudioKit added it.

## Using with AI assistants (Claude Skill)
The package ships an [Agent Skill](https://docs.claude.com/en/docs/agents-and-tools/agent-skills/overview) in
`Skills~/unity-game-studio-kit/` that teaches AI coding assistants how to install, update and troubleshoot the
studio. *Sync Package Skills* (or `--sync-package-skills`) copies it into `.claude/skills` with the skills of
your other packages. (The `~` suffix makes Unity ignore the folder.)

## Design
The decisions behind the studio (roster, pipeline, gates, generation, profiles) are recorded in
[Documentation~/STUDIO-DESIGN.md](Documentation~/STUDIO-DESIGN.md).

## License
This project is licensed under the [MIT License](LICENSE.md).
