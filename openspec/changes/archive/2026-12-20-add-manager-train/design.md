# Design: add-manager-train

## Context
Phase 1 (`add-manager-shell`) delivered the window, navigation, jobs, settings and the diagnostic log. The training
workflows exist in `Yaar.Application` (`GymService`, `ProjectService`, `RuleDocsService`); the manager only adds
input and output (decision 43). Pages of this change replace the planned pages "Rules" and "Gym".

## Goals / Non-Goals
- Goals: rule from untested to `observe` in three clicks (board "Klickanalyse"); measurement keeps running when the
  window is closed; every result and failure visible and in the log.
- Non-Goals: rule development from review comments ("New rules", roadmap 7); "In reviews" numbers and the readiness
  hint (need the review triage of phase 3 and the reporting of phase 5); an own model call for improving (later).

## Decisions

### D1 Next action per rule in the application layer
`RuleRow` gets `Action` (`AddCases`, `Measure`, `Improve`, `ReleaseObserve`, `ReleaseReleased`, `None`), computed in
`ProjectService.Overview` from status, cases and the last measurement: draft without both case kinds → add cases;
draft never measured → measure; draft measured without a passing model → improve; draft with a passing model →
release as observe; observe → release as released; released, deprecated, disabled → none. The text column `Next`
of the command line stays as it is.

### D2 Measurement in the manager
`GymService.Run` takes a `CancellationToken` and passes it to `GymMeasure`. The manager runs one measurement per job;
`GymRunFinished` events update a box table (model × case) on the UI thread. After the run the result file is written
as on the command line. "Stop" cancels the job; the status file says "failed" and nothing is written. At most the
running measurements of `GymRuns` (default 3) run at once; the manager shows the refusal text of `Prepare`.

### D3 Measure untested
`TrainService.Untested(root)` lists rules with action `Measure` and their upper bound of calls (cases × gym models ×
runs). One confirmation names rules and calls; the rules are measured one after the other. Costs are shown per
measurement afterwards; before, only the number of calls is known.

### D4 Release
The release panel asks `GymService.Classify` for level and severity (one model call, as a job), shows the reason and
similar rules, and lets the user change both (levels from `yaar.json`, severities fixed). "Release and commit" calls
`GymService.Release` with commit; "Push the rule repository afterwards" calls `TrainService.Push` (fast-forward push
of the rule branch only). Demote to observe is always offered for released rules.

### D5 Improve and add cases in OpenCode
`AssistantService.OpenCodeStart(folder)` returns how to open OpenCode in a folder: with OpenCode Desktop the link
`opencode://open-project?directory=<folder>`, else the command `opencode <folder>` in a new console window, else
nothing (download hint). The manager copies the prompt to the clipboard ("Use the skill yaar-gym-improve for rule
<id> in project <name>." / "Add a synthetic bad and a good test case for rule <id> with yaar gym add-case.") and says
so. The project link of OpenCode Desktop is new and not yet stable; the message always names the folder, so the user
can open it by hand.

### D6 Rule folder state and history
`RuleRepository.State(folder, branch, fetch)` returns branch, head, commits ahead and behind `origin/<branch>` (after a
fetch when asked) and uncommitted changes; `Push(folder, branch)` pushes only a fast-forward of that branch;
`History(folder, file, max)` lists date, author, subject. `TrainService` wraps them for the project.

## Risks / Trade-offs
- OpenCode Desktop project link may not open the folder in every version → folder named in the message, prompt on
  the clipboard.
- A measurement started in the manager ends when the manager exits → the window close keeps the manager running; Exit
  asks when jobs run.
