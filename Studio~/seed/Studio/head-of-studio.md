---
# Head of Studio profile. The studio reads this file first in every session.
# /studio-start fills it in with you; edit it any time. GameStudioKit never overwrites it.
studio_name: ""
head_of_studio: ""            # how the studio addresses you
language: en                  # language the studio talks to you in
document_language: en         # language of studio documents under Studio/ (agent and skill files stay English)
stack_profile: core-game-template   # core-game-template | generic-unity
rigor: minimal                # minimal | standard | full
art_style: both               # 2d | 3d | both
platforms: [android, ios]
genre: ""
project:
  state: new                  # new | existing | template
  unity_project: ""           # Unity project folder relative to the repository root ("." when it is the root)
  unity_version: ""
modules:                      # optional agents and departments
  ua_creative_producer: false
  network_programmer: false
  ai_programmer: false
  narrative_localization: false
generation:
  providers: [local]          # unity-ai | ludo | meshy | elevenlabs | local (first available is used)
  ask_before_paid_call: true
  budget_per_session: 0       # credits; 0 = ask every time
approvals:
  gates: head-of-studio       # every gate is approved by you
  studio_documents: ask       # ask | auto  (writes under Studio/)
  code_and_assets: ask        # ask | auto  (writes under Assets/, Packages/, .claude/)
  commits: ask                # the studio never commits or pushes without your instruction
---

# Notes for the studio

Anything the studio should always know: your taste, references you like, things to avoid,
publisher requirements, deadlines.
