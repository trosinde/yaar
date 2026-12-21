# Tasks: add-review-transfer

## 1. Core and application layer
- [ ] 1.1 `ReviewResult.Imported` (optional, exported and imported time); older files stay readable. Verify: `ReviewStoreTests.Old_review_without_imported_reads`.
- [ ] 1.2 `ReviewTransferService` in `Yaar.Application`: export (project, repository, since; latest plus history; nothing else) and file format `yaar-reviews/1`. Verify: `ReviewTransferTests.Export_holds_reviews_and_history_only` on synthetic reviews under a temporary folder.
- [ ] 1.3 Import plan with states new, newer, same, older, not possible and the checks of design "Import". Verify: `ReviewTransferTests` per state, `Unknown_repository_is_not_possible`, `Path_with_dots_is_not_possible`, `File_over_limit_is_refused`.
- [ ] 1.4 Import writes all or nothing (temporary folder, move), blocked while a job runs; older reviews only into the history. Verify: `ReviewTransferTests.Failing_write_changes_nothing`, `Older_review_goes_to_history_only`.
- [ ] 1.5 Money: imported reviews left out of `ReportingService.Pulse` and cost sums of saved reviews, never in the usage outbox; an own review of the same commit drops the mark. Verify: `ReportingServiceTests.Imported_review_costs_nothing_today`, `ReviewTransferTests.Import_writes_no_usage`, `ReviewerTests.Own_review_replaces_imported`.
- [ ] 1.6 Scheduled run skips a pull request whose imported review has the current source commit. Verify: `ProjectWorkspaceTests.Imported_review_counts_as_reviewed`.

## 2. Clients
- [ ] 2.1 Manager: second card "Review results" on Settings › Export and import, apart from "Settings"; preview list like the settings import; "imported <date>" in the review list; UI guideline entry. Verify: `SettingsTransferViewModelTests.Review_results_card_exports_and_imports`, `ReviewPagesTests.Imported_review_is_marked`, `DesignGuidelineTests`.
- [ ] 2.2 Command line `yaar review export <file> --project <name> [--repository <url>] [--since <date>]` and `yaar review import <file> [--dry-run]`. Verify: `ReviewCommandTests.Export_and_import_review_results`.

- [ ] 2.3 YAAR Web: section "Review results" on Admin › Project settings with upload (200 MB), preview, import and download; 403 for reviewers; audit log entry; page listed in the UI guideline. Verify: end-to-end test in `Web end-to-end (Linux)` (manager file into web, reviewer 403, download imports in a manager), `WebDesignTests`.

## 3. Docs
- [ ] 3.1 Manual chapters 3, 4, 8, 13, 15 and 16, README; decision 123 in `docs/decisions.md`; roadmap row 16h; screenshots by the workflow after the merge. Verify: `build/check-docs.py`.
