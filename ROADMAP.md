# GameStudioKit Roadmap

Planned work after **0.1.0** (skeleton). Each phase is designed with the Head of Studio in Q&A form and
recorded in `Documentation~/STUDIO-DESIGN.md` before it is written.

## 0.2.0 — Leadership and the core loop
- Agents: `creative-director`, `technical-director`, `producer`.
- Skills: `studio-start` (fills the Head of Studio profile), `brainstorm`, `gate-check`, session state handling.
- Templates: concept, gate review.

## 0.3.0 — Design and engineering
- Game Design and Engineering agents.
- Skills: `gdd`, `tdd`, `backlog`, `dev-task`, `code-review`.
- Stack profiles: `core-game-template`, `generic-unity`; knowledge checklists from the Head of Studio's notes
  (principles, DI, patterns, CPU/GPU/UI/mobile optimisation).
- Path-scoped rules for gameplay, UI, editor and test code.

## 0.4.0 — Art, technical art and audio with generation
- Art, Technical Art and Audio agents.
- `generate-asset` skill and providers: `local` fallback, Unity AI Generators, Ludo AI, Meshy, ElevenLabs.
- Asset specs, staging, validation (import settings, budgets) and provenance records.

## 0.5.0 — QA and publishing
- QA and Publishing & LiveOps agents; `playtest`, `marketability-test`, `soft-launch`, `launch`, `liveops` skills.
- Optional modules: `ua-creative-producer`, `network-programmer`, `ai-programmer`, Narrative & Localization.

## 0.6.0 — Hooks
- Hook scripts and their registration in `.claude/settings.json` (merged without touching user settings).

## 1.0.0 — Release
- CoreGameTemplate depends on GameStudioKit.
- Studio dashboard window (GDD/TDD/sprint overview) and TaskManagement integration (backlog ↔ task assets).
