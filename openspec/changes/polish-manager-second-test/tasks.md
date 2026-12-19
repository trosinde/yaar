# Tasks: polish-manager-second-test

## 1. Look
- [x] 1.1 `Themes/Controls.xaml` with the templates (D1). Verify: `DesignGuidelineTests.Every_standard_control_has_a_night_ops_template`, `Screen_follows_the_guideline(Themes/Controls.xaml)`; pictures of the workflow "Screenshots" (artifacts `screenshots` and `controls`).
- [x] 1.2 Title bar (D2). Verify: `DesignGuidelineTests.Title_bar_takes_the_colours_of_the_window`; picture `title-bar.png`.
- [x] 1.3 Tables without fixed height, wheel to the page (D3). Verify: `DesignGuidelineTests.Tables_have_no_fixed_height`; CI build.
- [x] 1.4 Guideline sections 2, 5, 6 and 8. Verify: review in the pull request.
- [ ] 1.5 Owner looks at drop-downs, tabs, date picker, title bar and the model check on his computer. Verify: owner confirms.

## 2. Gym models
- [x] 2.1 Card "Models" on the gym page (D6). Verify: `TrainPagesTests.Gym_page_chooses_gym_models_and_default_model`; picture `gym-models.png`.

## 3. Long reads
- [x] 3.1 `LoadAsJob` for costs, quality report, coverage, comment threads, new rules (D4). Verify: `ReportingPagesTests.Reading_costs_is_a_job_with_its_error_in_the_jobs_list`, `Reports_that_ask_azure_devops_are_jobs`.
- [x] 3.2 Steps and Stop while reading the costs. Verify: `CostServiceTests`.
- [x] 3.3 History of all rules in two git commands (D5). Verify: `RuleHistoryTests`.
- [ ] 3.4 Owner compares the first opening of Costs with before. Verify: log line "perf · CostsPageViewModel".

## 4. Docs
- [x] 4.1 Decisions 68 and 69, manual chapters 04, 05, 07, 10 and 11. Verify: `ManualTests`, docs check in CI.
