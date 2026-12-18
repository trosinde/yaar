# Tasks: add-manager-train

## 1. Application and core additions
- [ ] 1.1 `RuleRow.Action` (D1) in `ProjectService.Overview`; `Next` text unchanged. Verify: `ManagerTrainTests` in `Yade.Application.Tests` over the demo rules and a temporary rule folder; `Yade.Cli.Tests` unchanged and green.
- [ ] 1.2 `GymService.Run` with cancellation (D2). Verify: test with a fake endpoint that cancels after the first call: `OperationCanceledException`, status file "failed".
- [ ] 1.3 `TrainService`: `Untested` with calls (D3), `Detail` (rule, text, cases), `State`, `Push`, `History` (D6). Verify: tests with a temporary bare repository and clone (ahead, behind, push refused when not fast-forward).
- [ ] 1.4 `AssistantService.OpenCodeStart` (D5). Verify: tests for desktop, PATH only and none.

## 2. Manager view models
- [ ] 2.1 `RulesPageViewModel` (filters, next buttons, folder state, actions). Verify: `TrainPagesTests` with the demo rules copied into a git folder.
- [ ] 2.2 `RuleDetailViewModel` (tabs, ladder, actions) and `ReleaseViewModel` (proposal, release, push, demote). Verify: `TrainPagesTests` (release refused without good case; demote commits).
- [ ] 2.3 `GymPageViewModel` with live table, stop and endings, "Measure untested" confirmation. Verify: `GymPageTests` with a fake measurement source (events, stop, three endings, question text).
- [ ] 2.4 OpenCode start and prompt on the clipboard; Exit question while jobs run. Verify: tests with the fake shell.

## 3. Responsive window (owner request 18.12.2026)
- [ ] 3.0 `BusyViewModel` (background load, wait text, newest load wins) for rules page, rule detail, gym, search index, branch check of the project picker and OpenCode detection; bar for running jobs over every page; Exit question. Verify: tests await `Loading` instead of reading synchronously (`ShellTests`, `TrainPagesTests`); manual check on Windows: window reacts during a measurement and while a large rule folder loads.

## 4. Views
- [ ] 4.1 WPF pages Rules, Rule detail with release panel, Gym. Verify: CI build; manual check on Windows against the boards "Work · Train · Rules", "Rule detail", "Gym".

## 5. Docs
- [ ] 5.1 Decisions 51 (training before review) and 52 (responsive window), roadmap 11b/11c swapped, manual chapter of the manager, project document. Verify: review in the pull request.
