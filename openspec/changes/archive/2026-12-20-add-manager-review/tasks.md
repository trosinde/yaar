# Tasks: add-manager-review

## 1. Application layer
- [x] 1.1 `TriageStore` (D1). Verify: `ReviewWorkflowTests` (record, load, decision bound to the source commit, no finding text in the file).
- [x] 1.2 `ReviewWorkflow` (D2): rows, run with skip and cancel, queue order, decide, excerpt, overview, missed, URL. Verify: `ReviewWorkflowTests` end to end with a local git repository, fake Azure DevOps and fake models.

## 2. Manager
- [x] 2.1 To do, Open pull requests, Run review, Last run view models with background loads and last filters (D3, D4). Verify: `ReviewPagesTests`.
- [x] 2.2 Finding queue with P/F/S/K, reason, "Measure again now", missed problem. Verify: `ReviewPagesTests` (post reaches the fake host, wrong adds a good case, skip stored, back).
- [ ] 2.3 WPF pages and keys P/F/S/K. Verify: CI build; manual check on Windows against the boards.
  CI build green (`86f406e`); the manual check on Windows is open for the owner.

## 3. Docs
- [x] 3.1 Decision 53, roadmap, manual chapter. Verify: review in the pull request.
  Also chapter 13 (pull request check in the pipeline): what to prepare in Azure DevOps now; the YAAR gate stays roadmap 10.

## 4. Code scanning
- [x] 4.1 CodeQL notes of pull request #54 fixed instead of only resolved: typed values (`Loaded`) instead of casts in the background loads of the review pages, typed switch in `ReviewSession.Selection`, response helpers in the fake Azure DevOps and offline test handlers. Verify: CodeQL check shows no open note for these files; build and tests green.
