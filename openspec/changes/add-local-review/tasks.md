# Tasks: add-local-review

## 1. Projects and overview

- [x] 1.1 `ProjectSettings` and `yade projects [add|remove]`, `--project` expansion (D1). Verify: `ProjectSettingsTests`,
  `ProjectsCommandTests` (add/list/remove, missing folder, expansion for gym, rules and review).
- [x] 1.2 `yade rules list` (status, cases, last measurement, next step). Verify: `ProjectsCommandTests.Rules_list_shows_status_cases_and_next_step`.

## 2. Azure DevOps and review

- [x] 2.1 `AzureDevOpsRepo` and `AzureDevOpsHost` (D2). Verify: `AzureDevOpsTests` (URL forms, bad URLs, list with token, comment on a line).
- [x] 2.2 `RepoCache.EnsureCommit`, `Reviewer` (D3). Verify: `ReviewerTests` on a local repository with a feature branch
  (single rule finding, skipped rule, active selection, comment text, saved review).
- [x] 2.3 `yade review prs|run|apply|false-positive` (D4, D5). Verify: `ReviewCommandTests` (list, run, apply, changed
  pull request refused, false positive, unknown finding).

## 3. Skill and documentation

- [x] 3.1 `skills/yade-review/SKILL.md`, `docs/review.md`, `docs/try-it.md` (D6). Verify: review in the pull request.

## 4. Owner

- [ ] 4.1 The owner runs `docs/try-it.md` against a real project and real models. Verify: owner confirms each step
  (no project data is committed).
