# Tasks: fix-costs-count-every-call

## 1. Recording
- [ ] 1.1 `UsageRecord.Kind` (`review`, `rule-test`, `cost-only`) and `UsageEntry.Status`; records without them still parse (kind `review`, status from the current rule). Verify: `UsageRecordTests.Old_records_parse_with_defaults`, `Entries_keep_the_status_at_run_time`.
- [ ] 1.2 `ReviewService.Save` records single-rule runs as `rule-test`, switched-off statistics as `cost-only`, and keeps records without remote in the outbox with the new message. Verify: `ReviewServiceTests.Single_rule_run_is_recorded_for_cost_only`, `Switched_off_stats_record_cost_only`, `No_remote_keeps_the_record_local`.
- [ ] 1.3 `StatsService` and usage per rule ignore `rule-test` and `cost-only`. Verify: `StatsServiceTests.Usage_ignores_cost_only_records`.

## 2. Cost report
- [ ] 2.1 `CostReport.Build` prices calls without stored cost from their tokens with the current price list; unpriced and usage-less calls are carried with their models, never added as 0. Verify: `CostReportTests.Price_added_later_prices_old_calls`, `Unpriced_calls_are_named_not_zero`.
- [ ] 2.2 Execution split by status at run time; single-rule runs counted under their rule. Verify: `CostReportTests.Observe_rules_cost_money`, `Rule_tests_count_as_execution`.
- [ ] 2.3 `CostService` counts the outbox records of a folder without remote as "this computer only". Verify: `CostServiceTests.Local_records_without_remote_are_counted_and_named`.

## 3. Amounts everywhere
- [ ] 3.1 One text for an amount with a rest (`12.40 USD + 37 calls without price`) used by the review run header, the review overview page, the quality report tile, the To do tile and `yade report costs`. Verify: `ReviewOverviewTests.Header_shows_priced_sum_and_rest`, `ReportCommandTests.Costs_name_calls_without_price`.

## 4. Manager
- [ ] 4.1 Monthly stacked chart execution/training above the tables, running month with outline, forecast month, mark for unpriced calls, click selects the month; cards with released/observe split; note with models and link to Settings › Models (board "Reporting · Costs"). Verify: `CostsPageViewModelTests.Chart_has_a_bar_per_month_with_both_parts`, `Click_on_a_bar_selects_the_month`.
- [ ] 4.2 UI guideline: chart colours from tokens only; new component "stacked month bar" listed in `docs/design/ui-guideline.md`. Verify: `DesignGuidelineTests`.

## 5. Docs and plan
- [ ] 5.1 Owner decision (every call counts, unknown is never 0, price at report time) in `docs/decisions.md`, roadmap row, manual chapter 10, README cost section. Verify: docs check in CI (`build/check-docs.py`).
