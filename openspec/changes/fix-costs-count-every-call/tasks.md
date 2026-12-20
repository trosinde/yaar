# Tasks: fix-costs-count-every-call

## 1. Recording
- [x] 1.1 `UsageRecord.Kind` (`review`, `rule-test`, `cost-only`) and `UsageEntry.Status`; records without them still parse (kind `review`, status from the current rule). Verify: `UsageStatsTests.Old_records_parse_with_defaults`, `Entries_keep_the_status_at_run_time_and_cost_only_records_keep_no_outcome`.
- [x] 1.2 `ReviewService.Save` records single-rule runs as `rule-test`, switched-off statistics as `cost-only`, and keeps records without remote in the outbox with the new message. Verify: `ReviewCommandTests.Review_of_the_active_rules_records_usage_and_a_single_rule_counts_for_cost_only`, `Review_without_rule_remote_keeps_the_cost_on_this_computer`, `UsageStatsTests.Entries_keep_the_status_at_run_time_and_cost_only_records_keep_no_outcome`.
- [x] 1.3 `StatsService` and usage per rule ignore `rule-test` and `cost-only`. Verify: `UsageStatsTests.Usage_ignores_cost_only_records`.

## 2. Cost report
- [x] 2.1 `CostReport.Build` prices calls without stored cost from their tokens with the current price list; unpriced and usage-less calls are carried with their models, never added as 0. Verify: `CostReportTests.Price_added_later_prices_old_calls`, `Unpriced_calls_are_named_not_zero`, `Gym_run_without_cost_is_priced_from_its_tokens`.
- [x] 2.2 Execution split by status at run time; single-rule runs counted under their rule. Verify: `CostReportTests.Observe_rules_cost_money`, `Rule_tests_count_as_execution_but_not_as_reviewed_pull_requests`.
- [x] 2.3 `CostService` counts the outbox records of a folder without remote as "this computer only". Verify: `CostServiceTests.Local_records_without_remote_are_counted_and_named`.

## 3. Amounts everywhere
- [x] 3.1 One text for an amount with a rest (`12.40 USD + 37 calls without price`) used by the review run header, the review overview page, the quality report tile, the To do tile and `yade report costs`. Verify: `ReviewOverviewTests.Header_shows_priced_sum_and_rest`, `Review_saved_without_runs_is_read_from_skipped_errors_and_findings`; `yade report costs` prints the Markdown of `CostReportTests.Unpriced_calls_are_named_not_zero`.

## 4. Manager
- [x] 4.1 Monthly stacked chart execution/training above the tables, running month with outline, forecast month, mark for unpriced calls, click selects the month; cards with released/observe split; note with models and link to Settings › Models (board "Reporting · Costs"). Verify: `ReportingPagesTests.Costs_chart_has_a_bar_per_month_and_a_click_selects_the_month`, `Costs_page_without_a_rule_remote_shows_this_computer_only`.
- [x] 4.2 UI guideline: chart colours from tokens only; component "Cost chart" listed in `docs/design/ui-guideline.md`; years and months tables no longer give the first column all the width. Verify: `DesignGuidelineTests`.

## 5. Docs and plan
- [x] 5.1 Owner decision (every call counts, unknown is never 0, price at report time) in `docs/decisions.md`, roadmap row, manual chapter 10, README cost section. Verify: docs check in CI (`build/check-docs.py`).
