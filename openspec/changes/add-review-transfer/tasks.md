# Tasks: add-review-transfer

## 1. Core and application layer
- [x] 1.1 `ReviewResult.Imported` (optional, exported and imported time); older files stay readable. `ReviewStore.ToJson`, `FromJson`, `HistoryFileOf`, `TrimHistory`. Verify: `ReviewTransferTests.New_review_is_imported_marked_and_with_its_saved_time`, existing `ReviewStore` tests.
- [x] 1.2 `ReviewTransferService` in `Yaar.Application`: export (project, repository, since; latest plus history; nothing else) and file format `yaar-reviews/1`. Verify: `ReviewTransferTests.Export_holds_reviews_and_history_only`, `Export_since_leaves_older_pull_requests_out`.
- [x] 1.3 Import plan with states new, newer, same, older, not possible and the checks of design "Import". Verify: `ReviewTransferTests.Newer_review_replaces_the_latest_one`, `Same_commit_cannot_be_chosen`, `Unknown_repository_is_not_possible`, `Path_outside_the_repository_is_not_possible`, `Pull_request_number_must_be_positive`, `Other_file_is_refused`.
- [x] 1.4 Import writes all or nothing, keeps the saved time; older reviews only into the history; blocked while a job runs (manager and web). Verify: `ReviewTransferTests.Failing_write_changes_nothing`, `Older_review_goes_to_history_only`.
- [x] 1.5 Money: imported reviews left out of "Today", never in the usage outbox; an own review of the same commit drops the mark. Verify: `ReviewTransferTests.Imported_review_costs_nothing_today`, `Import_writes_no_usage`, `Own_review_replaces_imported`.
- [x] 1.6 The schedule takes an imported review of the current commit as reviewed (no code change: `ReviewSchedule.IsCurrent` compares the commit). Verify: `ReviewTransferTests.Imported_review_counts_as_reviewed_for_the_schedule`.

## 2. Clients
- [x] 2.1 Manager: `ReviewTransferView` below the settings on Settings › Export and import, apart by a line; preview list like the settings import; "imported <date>" in the review list; file dialogs for `*.yaar-reviews`; UI guideline entry. Verify: `ReviewTransferViewModelTests`, `DesignGuidelineTests`.
- [x] 2.2 Command line `yaar review export <file> --project <name> [--since <yyyy-MM-dd>]` and `yaar review import <file> [--dry-run]`. Verify: service tests above; usage text in `CommandLine`.
- [x] 2.3 YAAR Web: card "Review results" on Admin › Settings with upload (200 MB), preview, import and download; 403 for reviewers; audit log entry; page listed in the UI guideline. Verify: `ReviewTests` in `Web end-to-end (Linux)` (download, the same file with an older commit as "older", ticked and imported into the history, reviewer 403), `WebDesignTests`.

## 3. Docs
- [x] 3.1 Manual chapters 3, 4, 8, 13, 15 and 16, README; decision 124 in `docs/decisions.md`; roadmap row 16h; screenshots by the workflow after the merge. Verify: `build/check-docs.py`.
