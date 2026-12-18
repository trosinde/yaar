# Tasks: add-guided-project-setup

## 1. Model and checks

- [x] 1.1 `Project` with `Branch`, `RulesRepository`, `RulesBranch`; old entries stay readable (D3). Verify: `ProjectSettingsTests`.
- [x] 1.2 Azure DevOps: list branches and default branch; pull requests filtered by target branch (D2, D4). Verify: `AzureDevOpsTests`.
- [x] 1.3 Rule repository: `ls-remote` branches, clone on a branch, reuse an existing clone, current branch of a folder (D2). Verify: `RuleRepositoryTests` on local `file://` repositories.
- [x] 1.4 Stale-measurement test sets the rule's file time itself (File.Copy keeps the source time on Windows). Verify: `GymResultsTests` passes on a fresh and an old clone.

## 2. Dialogue

- [x] 2.1 `yade projects add` dialogue with checks, retries, summary, cancel (D1, D2). Verify: `ProjectDialogTests` (complete dialogue, wrong branch, cancel, no at the summary, rules by folder, gym models written).
- [x] 2.2 `yade projects edit|show` (spec). Verify: `ProjectDialogTests.Edit_keeps_values_on_enter`, `ProjectDialogTests.Show_prints_the_project`.
- [x] 2.3 Options without dialogue (D5). Verify: `ProjectDialogTests` (options without dialogue, unknown branch option).

## 3. Branches in use

- [x] 3.1 `--project`: rule branch check, target branch for `review prs` (D4). Verify: `RuleRepositoryTests.Wrong_branch_stops_with_the_checkout_hint`, `AzureDevOpsTests.Pull_requests_are_filtered_by_target_branch`.
- [x] 3.2 `yade projects sync <name>` (D4). Verify: `RuleRepositoryTests.Sync_fast_forwards_and_refuses_when_diverged`.

## 4. Documentation

- [x] 4.1 `docs/review.md` projects section, `docs/try-it.md` step 7, skill `yade-review` step 1. Verify: review in the pull request.

## 5. Owner

- [ ] 5.1 The owner adds a real project with the dialogue. Verify: owner confirms (no project data is committed).
