# Tasks: change-model-access-optional

## 1. Application layer
- [x] 1.1 `ModelSettings` reads and writes both sources switched off; old files unchanged (D3). Verify: `SetupCommandTests.Both_sources_switched_off_is_valid_and_keeps_url_and_prices`, `ModelAccessStateTests.None_for_now_works_without_a_settings_file`.
- [x] 1.2 `ModelAccessState` from settings, key and known sign-in (D1, D2). Verify: `ModelAccessStateTests`, one test per state and `With_both_sources_one_usable_source_is_enough`.
- [x] 1.3 No model call without access. Verify: `ModelAccessStateTests.None_for_now_keeps_the_endpoint_and_starts_no_call` with a handler that fails on every request.

## 2. Manager
- [x] 2.1 "None for now" in assistant and settings; required steps and tray follow (D3). Verify: `ModelAccessTests.Assistant_finishes_without_model_access`.
- [x] 2.2 Copilot sign-in remembered, asked at the start while it is missing (D2). Verify: `ModelAccessTests.Copilot_sign_in_is_remembered`, `A_sign_in_from_the_command_line_is_found_at_the_next_start`, `A_model_check_of_an_earlier_version_proves_the_sign_in`.
- [x] 2.3 Train: buttons, "New rules", next steps and numbers (D4). Verify: `ModelAccessTests.Without_access_no_training_button_is_shown_and_hidden_steps_do_not_wait`.
- [x] 2.4 Review and reporting: buttons that start a review. Verify: `ModelAccessTests.Without_access_no_review_starts_but_findings_can_be_decided`.
- [x] 2.5 Hint line and change without restart (D5, D6). Verify: `ModelAccessTests.Buttons_come_back_after_the_key_is_stored_without_a_restart`, `A_failed_call_hides_nothing`.
- [x] 2.6 Automation starts no review. Verify: `ModelAccessTests.Automation_without_access_starts_nothing`; the statistics tests in `AutomationTests` run without a key.

## 3. YAAR Web
- [x] 3.1 Buttons and hint per project, text by role (D5). Verify: end-to-end `ReviewTests` opens the project without a key first.
- [x] 3.2 Server refuses review, measurement, schedule and webhook (D7). Verify: `WebAppTests.Without_an_api_key_the_server_queues_no_review_and_no_measurement`, `Webhook_without_an_api_key_answers_success_and_queues_nothing`.

## 4. Command line
- [x] 4.1 `yaar setup` choice 4 (D8). Verify: `SetupCommandTests.None_for_now_asks_for_no_key_and_goes_on_with_the_project`.

## 5. Docs and look
- [x] 5.1 UI guideline: changed screens and the new component `ModelAccessHint`. Verify: `DesignGuidelineTests`, `WebDesignTests`.
- [x] 5.2 Decision 87, roadmap 11j, manual with the table "Without model access". Verify: `ManualTests`, docs check in CI.
- [ ] 5.3 Owner: new Windows user, setup with "None for now", look at rules and reports, store a key, measure. Verify: owner confirms.
