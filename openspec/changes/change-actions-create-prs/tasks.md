# Tasks: change-actions-create-prs

## 1. Repository state
- [x] 1.1 `build/RepositoryState.ps1`: `can_approve_pull_request_reviews = $true`; requirement updated. Verify: `openspec validate --all --strict` green.
- [x] 1.2 Docs: not affected – repository setting for the screenshot workflow; `docs/development.md` names it already.
- [ ] 1.3 Owner runs `/setup-repository` (local, `gh` with admin rights). Verify: `build/Test-RepositorySetup.ps1` passes, and the next merge of a manager change brings a screenshot pull request that the workflow merges itself.
