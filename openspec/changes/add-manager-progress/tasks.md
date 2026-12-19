# Tasks: add-manager-progress

## 1. Core and application
- [x] 1.1 `ReviewProgress` and progress plus token in `Reviewer.ReviewAsync` and `ReviewService.Run` (D2). Verify: `ReviewerTests` (fetching first, then one report per rule; cancelled token ends the review).
- [x] 1.2 `ReviewWorkflow.Run` step texts and stop inside a pull request (D2). Verify: `ReviewWorkflowTests` (step texts; stop during the first pull request saves nothing).

## 2. Manager
- [x] 2.1 Job start time, step, `CanStop`, stop, failed count; jobs list view model (D1). Verify: `JobsTests`.
- [x] 2.2 Steps for review, measurement, release, model check and update (D3). Verify: `ReviewPagesTests`, `TrainPagesTests`, `UpdateTests`.
- [x] 2.3 `OpenCodeLauncher.OpenAsync` and async commands (D4). Verify: `TrainPagesTests`.
- [ ] 2.4 WPF: jobs list popup from the sidebar, step on the run page. Verify: CI build; manual check on Windows.

## 3. Docs
- [x] 3.1 Manual: jobs list and which steps are long. Verify: review in the pull request.

## 4. Code scanning
- [x] 4.1 CodeQL notes of pull request #55 fixed instead of only resolved: two plain asserts instead of a tuple with a cast in `JobsTests`; the notes on `JobRegistry` and `UpdateViewModel` are the ones of #52, fixed there and kept when main was merged in. Verify: CodeQL check shows no open note for these files; build and tests green.
