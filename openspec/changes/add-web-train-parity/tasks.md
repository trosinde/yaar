# Tasks: add-web-train-parity

Work on the branch `change/add-web-train-parity`, so plan and code are one pull request. Start after `add-web-cost-estimate`
and `add-web-reporting` are merged, from the newest `main`.

## 1. Application layer
- [x] 1.1 `UntestedQuestion` into `Yaar.Application`, manager uses it unchanged (design D1). Verify: existing
  `GymPageViewModel` tests green, `TrainServiceTests` for the text.
- [x] 1.2 `ProjectWorkspace`: untested rules, write examples, write wiki pages (under the rule folder lock), missed case,
  readiness (D2–D4). Verify: `ProjectWorkspaceTests.Training_steps_of_the_manager_work_in_the_workspace`.

## 2. YAAR Web
- [x] 2.1 Train: "Measure untested" with the confirmation and estimate, one job per rule; hidden when nothing to measure or
  without model access. Verify: end-to-end `GymTests` (estimate shown, Cancel starts nothing).
- [x] 2.2 Train: "Write examples" and "Write wiki pages", changes listed, rules without examples with reason. Verify:
  end-to-end `GymTests` writes examples before "Commit and push"; wiki in `ProjectWorkspaceTests`.
- [x] 2.3 Findings: "Report a missed problem" (D3). Verify: end-to-end `ReviewTests` as reviewer; `ProjectWorkspaceTests` refuses `..` and line 0.
- [x] 2.4 "ready for released" on Train, gym page and To do (D4). Verify: readiness from `ReportingService.Observed` (tests of the manager's readiness); pages catch a statistics error.
  Owner check with a ready rule.
- [x] 2.5 Rule effectiveness: "Release as released" and "Back to gym" for admins (D5). Verify: end-to-end review stage (reviewer has no
  admin buttons); the server refuses reviewers (`Refuse`) and releases only a rule that is ready.
- [x] 2.6 UI guideline: changed pages in section 7 of `docs/design/ui-guideline.md`. Verify: `WebDesignTests`.

## 3. Docs and records
- [x] 3.1 Manual chapter 16: Train and findings in the browser; the hint on Train names only "Improve in OpenCode" and new rules
  from comments as manager-only. Verify: `ManualTests`, docs check in CI.
- [x] 3.2 Decision row (next free number): examples and wiki pages in the web only through "Commit and push"; roadmap row
  `13u add-web-train-parity`. Verify: docs check in CI.
- [x] 3.3 PR description lists "Visible UI changes". Verify: present in the pull request.

## Workflow follow-up
- Owner check: measure untested, write examples, report a missed problem and release a ready rule in the browser on his
  computer.
- After the merge: `/opsx:archive`. Wave 2 done; tell Claude in the chat so the project docs follow.
