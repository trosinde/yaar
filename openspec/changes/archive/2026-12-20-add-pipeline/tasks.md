# Tasks: add-pipeline

## 1. Implementation
- [x] 1.1 Bearer sign-in and thread location in Azure DevOps (D4). Verify: `ReviewCommandTests` (Authorization header).
- [x] 1.2 `ReviewService.Gate`: released rules, save, comments without doubles (D2). Verify: `ReviewCommandTests` (second run posts nothing).
- [x] 1.3 `yaar review pipeline` with exit codes and issues (D1, D3). Verify: `ReviewCommandTests` (exit 0, 2, 1; escaped issues).

## 2. Template and docs
- [x] 2.1 Step template `templates/azure-pipelines/yaar-pr-check.yml`. Verify: review in the pull request; a run on a test pull request in Azure DevOps by the owner.
- [x] 2.2 Manual chapter 13 and 08, decision 57, roadmap 10. Verify: review in the pull request.

## 3. Code scanning
- [x] 3.1 CodeQL note of pull request #61 fixed instead of only resolved: no cast in the thread list of the fake Azure DevOps. Verify: CodeQL check shows no open note for this file; build and tests green.
