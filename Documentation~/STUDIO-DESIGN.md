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
- Hook registration in `.claude/settings.json` is deferred (0.6.0).

## 9. Open questions

- Phase 0.2.0: content and frontmatter conventions of agents (tools, model, skills, memory), and the
  `studio-start` interview.
