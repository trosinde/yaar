# Tasks: add-guided-project-setup

## 1. Model and checks

- [ ] 1.1 `Project` with `Branch`, `RulesRepository`, `RulesBranch`; old entries stay readable (D3). Verify: `ProjectSettingsTests`.
- [ ] 1.2 Azure DevOps: list branches and default branch; pull requests filtered by target branch (D2, D4). Verify: `AzureDevOpsTests`.
- [ ] 1.3 Rule repository: `ls-remote` branches, clone on a branch, reuse an existing clone, current branch of a folder (D2). Verify: `RuleRepositoryTests` on local `file://` repositories.

## 2. Dialogue

- [ ] 2.1 `yade projects add` dialogue with checks, retries, summary, cancel (D1, D2). Verify: `ProjectDialogTests` (complete dialogue, wrong branch, cancel, rules by URL, rules by folder, models kept or chosen).
- [ ] 2.2 `yade projects edit|show` (spec). Verify: `ProjectDialogTests.Edit_keeps_values`, `ProjectsCommandTests`.
- [ ] 2.3 Options without dialogue (D5). Verify: `ProjectsCommandTests` (script, missing option).

## 3. Branches in use

- [ ] 3.1 `--project`: rule branch check, target branch for `review prs` (D4). Verify: `ProjectsCommandTests`, `ReviewCommandTests`.
- [ ] 3.2 `yade projects sync <name>` (D4). Verify: `ProjectsCommandTests` (fast-forward, refuses when diverged).

## 4. Documentation

- [ ] 4.1 `docs/review.md` projects section, `docs/try-it.md` step 7, skill `yade-review` step 1. Verify: review in the pull request.

## 5. Owner

- [ ] 5.1 The owner adds a real project with the dialogue. Verify: owner confirms (no project data is committed).
