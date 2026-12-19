# Tasks: polish-manager-first-use

## 1. Errors
- [x] 1.1 OpenCode Desktop detection (D1) and hint where the manager looked. Verify: `ManagerSupportTests` (names "@opencode-ai/desktop", "opencode", "opencode:// link", "opencode-desktop"); owner on Windows with OpenCode installed without admin rights.
- [x] 1.2 Update wiki writes and commits examples (D2), names rules without examples. Verify: `WikiPublishTests`, `TrainPagesTests` (question text).
- [x] 1.3 Run review stays and can be shown again (D3); PR number in Run review is a link. Verify: CI build; owner: start a review, change page, come back by the bar and by the job.
- [x] 1.4 Check box in Open pull requests (template column, select all). Verify: owner: one click ticks, "Review 2 selected …" opens Run review.
- [x] 1.5 Job row without fixed height; jobs list scrolls, running first, no stale step (D4). Verify: CI build; owner: no cut button at 100/125/150 %.
- [x] 1.6 Rule detail shows the wiki page and its link. Verify: CI build; owner with a published wiki.
- [x] 1.7 Gym overview from the rule repository. Verify: CI build; owner: all measured rules listed.
- [ ] 1.8 Examples missing for the owner's rules although the cases exist: check his `expected-findings.md` against the parser (cases with code). Verify: owner runs "Update wiki"; the message names rules without examples and why.

## 2. Simpler pages
- [x] 2.1 Rules page: Refresh, Update wiki, Push (when ahead), Measure untested (when any); tooltips; labelled filters. Verify: CI build.
- [x] 2.2 Sorting visible in every table. Verify: CI build; owner.
- [x] 2.3 Navigation groups, settings separated, Ctrl+K badge. Verify: owner.
- [x] 2.4 Open pull requests: column Created (age, sortable). Verify: CI build.
- [x] 2.5 Filters inside the column headers (Excel-like) instead of drop-downs: Category, Status, Level; View stays above the table. Verify: CI build; owner on Windows (filter in the header does not sort).
- [x] 2.6 Settings › Projects: "Sync rules" replaced by the same Refresh. Verify: `SetupAndSettingsTests.Refresh_of_a_project_without_rule_branch_validates_the_rules`.

## 3. First start and settings
- [x] 3.1 Without project every work page offers "Set up a project". Verify: CI build; owner on a fresh data folder.
- [x] 3.2 Project form closes after saving and selects the project; "Cancel" instead of "Close form". Verify: `SetupAndSettingsTests` still green.
- [x] 3.3 Copilot sign-in result stays next to the button. Verify: owner.
- [x] 3.4 Notifications and repository cache explained. Verify: review in the pull request.
- [x] 3.5 Choose gym models in the setup assistant (cheapest first), written to `yade.json` like the command line. Verify: `SetupAndSettingsTests.Gym_models_of_the_first_project_are_ticked_and_saved`.
- [x] 3.6 Own path for OpenCode when it is still not found. Done by `complete-settings` 1.4 (Settings › Assistant). Verify: as there.

## 4. Performance
- [x] 4.1 Perf lines (D5). Verify: owner navigates with his rule repository and sends the log lines "perf".
- [ ] 4.2 Cached pages and paging, decided from the perf lines. Waits for the owner's log lines "perf" (4.1); nothing is decided without them.

## 5. Docs
- [x] 5.1 Decision 59, manual chapters 04, 05, 06, 07, 08, 12 and 13, proposal. Verify: review in the pull request.
