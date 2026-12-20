# Tasks: add-report-fixed-before-merge

- [x] 1.1 History of saved reviews per source commit, at most 20, latest wins. Verify: `ReviewerTests.History_keeps_one_review_per_commit_and_the_latest_wins`, `History_counts_a_review_saved_before_the_history_existed`, `History_keeps_at_most_the_limit`.
- [x] 1.2 Counting of findings gone before the merge. Verify: `ReportingServiceTests.Fixed_before_merge_counts_findings_of_earlier_commits_that_are_gone_at_the_merge`, `Quality_report_reviews_new_pull_requests_once_and_counts_released_findings`.
- [x] 1.3 Card and column in the quality report, Markdown export. Verify: `DesignGuidelineTests`, workflow "Screenshots" renders the page.
- [x] 1.4 Decision 89, roadmap 11m, manual chapters 10 and 15, `docs/architecture.md`. Verify: docs check in CI, `ManualTests`.
- [ ] 2.1 Owner: after reviews of open pull requests and their merge, the quality report shows a number with its base. Verify: owner confirms.
