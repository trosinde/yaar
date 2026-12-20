# Design: add-web-train-parity

## Context
- `TrainService.Untested(root)` gives rules to measure with their most calls; the manager asks with
  `GymPageViewModel.UntestedQuestion`.
- `RuleDocsService.WriteExamples(root, null)` and `WriteWiki(root)` are deterministic, no model; `PublishWiki` commits and
  pushes on its own.
- `ReviewService.Missed(root, pullRequest, ruleId, file, line)` adds a bad case; the web's "Wrong" already adds a clean case to
  the local rule folder (decision 86).
- Readiness: `ReportingService.Observed(workflow, project)` / `Row(project, ruleId)` with `EffectivenessRow.Ready` and
  `Readiness`; thresholds in `yaar.json`.
- YAAR Web publishes the rule folder only through "Commit and push", a pull request that completes by itself (decision 98).

## Goals / Non-Goals
**Goals:** a project admin can train in the browser without the manager for everything that needs no AI assistant.

**Non-Goals:** "Improve in OpenCode" and new rules from review comments (stay in the manager, wave 3/4); the setting of
readiness thresholds (stays in the rule repository).

## Decisions
- **D1 One question text.** `UntestedQuestion` moves from `Yaar.Manager.Core` to `Yaar.Application` (next to `Untested`) so
  manager and web ask the same; the web adds the `CostEstimate` line. Confirmation is the signed form of
  `add-web-cost-estimate` with kind "gym" and the sorted rule ids.
- **D2 No second way to publish.** The web calls `WriteExamples` and `WriteWiki`, never `PublishWiki`: pages and examples go
  with "Commit and push" like releases, so there is one way into the rule repository and the commit waits for a click.
  Both run under the rule folder's lock of `ProjectWorkspace` (`RulesGate`).
- **D3 Missed.** Form fields: rule from the rules of the saved review, file as text, line optional. Changed while building: a
  saved review keeps no list of changed files, so the file is checked instead – a relative path in the repository, no `..`, no
  control characters, at most 400 characters; it is only written as text into the case. Rights: same as deciding on findings.
  The case goes into the local rule folder under its lock; the message names it.
- **D4 Readiness once per page.** `ProjectWorkspace.Readiness()` returns the observe rules with `Ready` and the checklist
  from the stored statistics, without reading comment threads (cheap); Train, gym page and To do use it. The checklist on rule
  effectiveness shows "N threads still active" only after "Read comment threads" (as in the manager).
- **D5 Release from effectiveness.** "Release as released" calls the existing `Release(ruleId, Released)` of the workspace;
  the message points to "Commit and push" as on the gym page.

## Risks / Trade-offs
- [Missed case for a file that the rule does not apply to or that is not in the pull request] → the gym shows the case and its
  result; the manager has the same free field.
- [Wiki pages of a large rule set change many files] → the rule folder card lists the changes before "Commit and push".
