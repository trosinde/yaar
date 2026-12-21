# Tasks: add-performance-reporting

## 1. Measure
- [x] 1.1 Record seconds per rule and per run in the usage record. Verify: `ReviewerTests` (times set), `ReviewCommandTests.Report_performance_counts_the_recorded_times` (record has times); old records still read (`UsageStatsTests.Old_records_parse_with_defaults`). Queue time of YAAR Web: moved to `add-web-workers`.

## 2. Application layer
- [x] 2.1 `PerformanceReport` (periods, per rule, marks) and `PerformanceService` over the records of `CostService.Records`. Verify: `PerformanceReportTests` on synthetic records, including records without time and rule tests.
- [x] 2.2 Server overview across projects (YAAR Web, Admin › Performance), shared rule repositories marked. Verify: end-to-end test.
- [x] 2.3 `yaar report performance` as Markdown and JSON. Verify: `ReviewCommandTests.Report_performance_counts_the_recorded_times`.

## 3. Clients
- [x] 3.1 No new design boards: layout of Reporting › Costs, screens listed in the UI guideline. Verify: `DesignGuidelineTests`.
- [x] 3.2 Manager page Reporting › Performance. Verify: `ReportingPagesTests.Performance_page_shows_the_periods_and_the_marks`, `ShellTests`, `DesignGuidelineTests`.
- [x] 3.3 YAAR Web Reporting › Performance (project admins) and Admin › Performance (server admins); reviewers get 403. Verify: `ReviewTests` in `Web end-to-end (Linux)`.

## 4. Docs
- [x] 4.1 Manual chapters Reports, Command line and YAAR Web, README; decision 122 in `docs/decisions.md`; screenshots by the workflow after the merge. Verify: `build/check-docs.py`.
