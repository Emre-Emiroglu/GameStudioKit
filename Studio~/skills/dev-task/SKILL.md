---
name: dev-task
description: Runs one backlog task of the GameStudioKit studio end to end — picks the task (by ID or the next ready one), confirms the plan with the Head of Studio, has the owner programmer implement it with EditMode tests, verifies compile/tests with the Unity CLI when available, gets the lead-programmer's review, updates the backlog and ends with editor steps and a suggested commit message. Use to implement, continue or fix a backlog task such as CORE-03 or a bug such as BUG-007, or when the user says "next task" or "let's code".
argument-hint: "[task or bug ID, e.g. CORE-03, BUG-007]"
---

# /dev-task

Run in the main session (producer). Follow the studio protocol (`studio-protocol` skill). Read
`Studio/head-of-studio.md` and `Studio/Production/active.md`. **Done = code + tests + review.**

## 1. Pick the task

- With an ID: find its section in `Studio/Production/backlog.md` (Grep the heading).
- With a `BUG-NNN` ID: the entry in `Studio/QA/bugs.md`. Goal = the bug no longer happens; acceptance =
  the reproduction steps now give the expected result **and a regression test that failed before the fix
  passes**. Statuses are the bug's (`in-progress` → `fixed`); after the review, `qa-tester` verifies
  (`verified` / `reopened`) when the QA department is installed.
- Without: the first `todo` task of the current milestone whose dependencies are all `done`; show it
  and ask to confirm (or pick another).
- Dependencies not done → say which and offer to run them first. Status `in-progress` in `active.md`
  from an earlier session → check its files and continue rather than restart.
- Owner agent missing → protocol "Missing agents".

## 2. Plan and approve

Delegate to `lead-programmer`, **no files written**: the implementation plan — files to create/change
(exact paths), approach in the stack profile's terms, tests to write, editor steps expected, risks or
questions. Present it in the Head of Studio's language and ask with AskUserQuestion (per
`approvals.code_and_assets`; at `auto` only ask the open questions): approve / change the approach /
not now. Mark the task `in-progress` in the backlog (table and section) and in `active.md`.

## 3. Implement, verify, review

Delegate to `lead-programmer` with Goal = the task, Write = the approved file list (code + tests), Done
when = the task's acceptance criteria. The lead briefs the owner specialist, gets the code and EditMode
tests, makes sure compile and tests were run with the Unity CLI when available (`unity-cli` skill) and
reviews (APPROVED / CHANGES REQUIRED, at most two fix rounds).

The hand-back must contain: files written, test results or **not verified**, review verdict and
findings, editor steps, suggested commit message. Files outside the approved list → ask the Head of
Studio before accepting them.

## 4. Close

- **APPROVED and tests passed (or not verifiable)** → status `done` (or `review` if the Head of Studio
  still has to do editor steps they want to check first). Add a log line: date, verdict, test result,
  "not verified" when applicable.
- **CHANGES REQUIRED after two rounds** or failing tests → status `blocked` with the reason; offer the
  next step (another round, a spike, a design question).
- Report to the Head of Studio in their language: what was built, test/verify result, the **editor
  steps** as a numbered checklist, the **suggested commit message** in a code block, and the next ready
  task. **Commit and push only if the Head of Studio explicitly asks** — then commit exactly the task's
  files with that message.
- Update `active.md` (last task, next task). When this was the milestone's last open task, suggest
  `/qa-pass`.
