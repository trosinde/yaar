# Tasks: add-direct-push

## 1. Review usage
- [x] 1.1 `ReviewWorkflow` collects once at the end of every run (D1); failure is a warning. Verify:
  `ReviewWorkflowTests.Run_end_collects_into_yade_stats` and `ReviewWorkflowTests.Collect_failure_keeps_run_done`
  (local bare rule repository; read-only remote for the failure).

## 2. Gym results
- [x] 2.1 `AzureDevOpsHost`: create pull request, set auto-complete (squash, delete source branch), read policy
  evaluations. Verify: `AzureDevOpsTests` against the fake Azure DevOps (request bodies, blocking policy by name).
- [x] 2.2 `RulePublisher` (D2, D3): own clone, branch `yade-gym/<time>-<id>`, one commit, push, pull request,
  auto-complete, wait up to 30 s. Verify: `RulePublisherTests.Results_go_through_a_pull_request_and_the_rule_folder_stays`
  (rule folder with an uncommitted edit and an unpushed commit stays unchanged),
  `RulePublisherTests.Blocking_policy_is_named_and_pull_request_stays`, `RulePublisherTests.Refused_push_keeps_results_local`.
- [x] 2.3 `GymService` publishes after every measurement and batch; `GymRelease` publishes instead of the local commit;
  `--no-push` on both. Verify: `GymCommandTests.Measure_publishes_one_pull_request_per_run`,
  `GymCommandTests.No_push_keeps_today`, `GymReleaseTests.Release_opens_a_pull_request`.
- [x] 2.4 Open pull requests of YADE in `stats/pull-requests.json` and on the gym page (D4). Verify:
  `ManagerTests.Active_yade_pull_requests_are_listed_until_completed`.
- [x] 2.5 "Sync rules" ignores result files that arrive with the same content (D5). Verify:
  `ProjectServiceTests.Sync_after_published_result_fast_forwards`.

## 3. Reporting
- [x] 3.1 `ReportingService` team report (D6) and `yade stats show` column `training USD`. Verify:
  `ReportingServiceTests.Team_report_counts_two_users_and_training`, `StatsCommandTests.Show_json_has_training_usd`.
- [x] 3.2 Cost overview first (D7): execution, training, total; per month, rule, model; price date and calls without price; export Markdown and CSV. Verify: `ReportingServiceTests.Cost_overview_splits_execution_and_training`, `ReportingServiceTests.Calls_without_price_are_counted_not_priced`, `ReportingServiceTests.Export_markdown_and_csv_match`.
- [x] 3.3 Forecast of rule execution per month (D8). Verify: `ReportingServiceTests.Forecast_extrapolates_running_month_and_averages_three_months`, `ReportingServiceTests.No_forecast_below_14_days`.
- [x] 3.4 Running year (actual plus projection) and projection of the next year, cascade year → month → rule → model (D9). Verify: `ReportingServiceTests.Year_expected_and_next_year_budget`, `ReportingServiceTests.Cascade_sums_match_on_every_level`.
- [x] 3.5 Development cost per rule and training forecast from new rules (D10), planned rules as input, expected year total. Verify: `ReportingServiceTests.Mean_training_cost_per_created_and_released_rule`, `ReportingServiceTests.Training_budget_from_planned_rules`, `ReportingServiceTests.Year_total_is_execution_plus_training`.
- [x] 3.6 Manager view "Costs and usage (team)". Verify: screenshot test of the view with synthetic data.

## 4. Docs
- [x] 4.1 Manual chapters 7, 8, 9, 10, 12, 13, 15; decision 67; roadmap row. Verify: `ManualTests`,
  `build/check-docs.py`, review in the pull request.

## 5. Owner check
- [ ] 5.1 The owner reviews a pull request in the manager. Verify: the record is on `yade-stats` within a minute,
  without waiting for 18:00.
- [ ] 5.2 The owner measures a rule. Verify: a pull request `yade-gym/…` is opened and completes by itself, or the gym
  names the blocking policy; the rule folder is unchanged; the team report shows the training cost.
