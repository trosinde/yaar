# Tasks: align-settings-with-setup

## 1. Forms and assistant
- [x] 1.1 Shared forms for model source, model check, project, gym models and OpenCode (D1, D2). Verify: `SetupAndSettingsTests.Assistant_steps_are_the_first_settings_sections`, `Typed_values_stay_between_assistant_and_settings`.
- [x] 1.2 Assistant with five steps (D2). Verify: `Model_source_step_asks_for_endpoint_and_key_and_stores_them_on_next`, `Model_source_step_needs_nothing_else_for_copilot_only`, `Assistant_goes_from_the_project_over_the_gym_models_to_done`, `Assistant_shows_the_current_project_and_goes_on_without_saving_it_again`.

## 2. Settings
- [x] 2.1 Sections in the order of the assistant, the rest below (D1). Verify: `ShellTests.Settings_are_an_area_with_the_setup_assistant_on_top`; pictures `settings-models.png`, `settings-prices.png`, `settings-projects.png`.
- [x] 2.2 State of the five parts (D4). Verify: `Model_check_is_remembered_until_the_source_changes`, `Settings_are_an_area_with_the_setup_assistant_on_top`.
- [x] 2.3 Form of the current project, question before typed values go (D3). Verify: `Another_project_form_asks_before_typed_values_go`.
- [x] 2.4 Minimum cases with the gym models (D5). Verify: `Minimum_cases_are_saved_with_the_gym_models_and_kept_by_the_project_settings`.
- [ ] 2.5 Owner goes through the assistant and the settings on his computer, including the branch drop-downs (D6, no test without a window). Verify: owner confirms.

## 3. Seen on the pictures of the last change
- [x] 3.1 Rules table: ids, filters and buttons are not cut in a window of 1280 px; filters say "All" and stay after a refresh. Verify: `TrainPagesTests.Rules_page_lists_the_demo_rules_with_one_next_step_each`; picture `rules.png` after the merge.
- [x] 3.2 Gym: gate 1 and result below the boxes instead of cut at the right; log lines wrap. Price headers fit. Verify: pictures `gym.png`, `settings-prices.png` after the merge.

## 4. Docs
- [x] 4.1 Decision 71, guideline section 7, manual, texts "Settings › …". Verify: `DesignGuidelineTests.Every_screen_is_listed_in_the_guideline`, `ManualTests`, docs check in CI.
