# GameStudioKit
GameStudioKit is a Unity package that installs an agent-based AI game studio into your project. You are the
**Head of Studio**; under you, departments of Claude Code agents (design, engineering, art, technical art,
audio, QA, publishing) take a game from concept through GDD, TDD and backlog to development, asset
generation, soft launch and live ops — the way a real studio does, with your approval at every gate.

> **Status: 0.2.0 — Studio Leadership.** The installer, the studio document skeleton, the Leadership agents
> (producer, creative-director, technical-director) and the `/studio-start`, `/brainstorm` and `/gate-check`
> workflows are in place. The other departments are being written one by one (see [ROADMAP.md](ROADMAP.md)).

## Features
* **Studio hierarchy**: 8 departments, 31 core agents, each department with a lead and at least two
  specialists; optional modules (UA creatives, network, AI, narrative & localization).
* **You are the Head of Studio**: gates, unresolved conflicts, paid asset generation, commits and pushes are
  always yours. Your profile (`Studio/head-of-studio.md`) sets language, stack, rigor, art style and budgets.
* **Industry pipeline**: Concept → GDD → TDD → backlog → development loop → playtest → soft launch → launch → live ops.
* **Stack profiles**: default profile for the [CoreGameTemplate](https://github.com/Emre-Emiroglu/CoreGameTemplate)
  stack (VContainer, SignalBus, ModelViewMediatorController, PersistentData, Pool, UniTask, PrimeTween) and a
  generic Unity profile.
* **Asset generation** (planned): provider-agnostic adapters for Unity AI Generators, Ludo AI, Meshy and
  ElevenLabs, with a free local fallback and a provenance record for every generated asset.
* **Safe installer**: tracks every installed file in a manifest; updates never overwrite files you modified,
  and `CLAUDE.md` / `AGENTS.md` only get a marked block.
* **Other agent clients**: skills mirrored into `.agents/skills` and an `AGENTS.md` block (optional).
* **AI Agent Skill**: `Skills~/unity-game-studio-kit` teaches AI assistants how to install, update and
  troubleshoot the studio.

## Getting Started
Install via UPM with git URL

`https://github.com/Emre-Emiroglu/GameStudioKit.git`

To install a specific version, append its tag, e.g. `https://github.com/Emre-Emiroglu/GameStudioKit.git#GameStudioKit-0.2.0`.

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

Without the Unity Editor, run the same installer from a shell (bash 3.2+, Git Bash on Windows):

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

**Managed** files are recorded with their hash in `.claude/gamestudiokit/install-manifest.txt`. On update a
file is replaced only if you have not modified it; files you modified or deleted are kept (unless you tick
*Overwrite files I modified or deleted*), and files the package no longer ships are removed only while unmodified.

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
