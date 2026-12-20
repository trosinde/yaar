# Tasks: change-model-access-optional

## 1. Application layer
- [ ] 1.1 `ModelSettings` reads and writes both sources switched off; old files unchanged (D3). Verify: `ModelSettingsTests.Both_sources_off_is_valid_and_keeps_url_and_prices`, `A_broken_file_stays_an_error`.
- [ ] 1.2 `ModelAccessState` from settings, key and known sign-in (D1, D2). Verify: `ModelAccessStateTests` with one case per state and "endpoint without key, Copilot signed in".
- [ ] 1.3 Automatic and manual reviews, measurements and classification refuse without access before any network call. Verify: `ModelAccessStateTests.No_call_without_access` with a handler that fails on every request.

## 2. Manager
- [ ] 2.1 "None for now" in assistant and settings; required steps and tray follow (D3). Verify: `SetupAndSettingsTests.Assistant_finishes_without_model_access`, `ManagerStatusTests.Ready_without_model_access`.
- [ ] 2.2 Copilot sign-in remembered and asked once (D2). Verify: `SetupAndSettingsTests.Known_sign_in_survives_a_restart`, `Unknown_sign_in_is_asked_once`.
- [ ] 2.3 Train: buttons, "New rules", next steps and numbers (D4). Verify: `TrainPagesTests.Without_access_no_training_button_is_shown`, `Release_stays_for_a_stored_measurement`, `Hidden_steps_do_not_wait`.
- [ ] 2.4 Review and reporting: buttons that start a review. Verify: `ReviewPagesTests.Without_access_no_review_can_be_started`, `Existing_findings_can_be_decided_without_access`.
- [ ] 2.5 Hint line and change without restart (D5, D6). Verify: `TrainPagesTests.Buttons_come_back_after_the_source_is_saved`, `A_failed_call_hides_nothing`.
- [ ] 2.6 Automation pauses reviews, statistics go on. Verify: `AutomationTests.Scheduled_run_without_access_starts_nothing`, `Statistics_are_collected_without_access`.

## 3. YADE Web
- [ ] 3.1 Buttons and hint per project, text by role (D5). Verify: `Yade.Web.Tests` for project admin and reviewer, with and without key.
- [ ] 3.2 Server refuses review, measurement, schedule and webhook (D7). Verify: `Yade.Web.Tests.Posted_form_without_access_is_refused`, `Webhook_without_access_answers_success_and_queues_nothing`.
- [ ] 3.3 End-to-end: project without key shows rules and no "Measure"; after the key is stored the button is there. Verify: job "Web end-to-end (Linux)".

## 4. Command line
- [ ] 4.1 `yade setup` choice 4 and early check of the model commands (D8). Verify: `SetupCommandTests.None_for_now_goes_on`, `GymCommandTests.Measure_without_access_says_how_to_set_it_up`, `ReviewPipelineTests.Without_access_the_check_fails`.

## 5. Docs and look
- [ ] 5.1 UI guideline: all changed screens. Verify: `DesignGuidelineTests`.
- [ ] 5.2 Decision 87, roadmap 11j, manual chapters of the proposal with a table "with and without model access". Verify: `ManualTests`, docs check in CI.
- [ ] 5.3 Owner: new Windows user, setup with "None for now", look at rules and reports, store a key, measure. Verify: owner confirms.
