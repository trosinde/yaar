# Tasks: sharpen-rule-writing

- [x] 1.1 Rule template with `Context` and the new hints. Verify: `RuleTemplateTests.First_update_writes_the_template_and_a_section_per_category_and_rules_still_load`.
- [x] 1.2 Candidates name a better tool; drafts may have `Context`. Verify: `CommentAnalysisServiceTests.A_problem_another_tool_finds_exactly_says_so_and_is_not_ticked`, `A_draft_is_an_english_rule_with_a_synthetic_bad_and_good_case`.
- [x] 1.3 "Improve" with the cause "not seen", `Context` and `applies_to`. Verify: `RuleImproveServiceTests.A_model_that_does_not_see_enough_gets_context_files_and_an_instruction_to_read`, `Context_keeps_what_stands_there_and_applies_to_is_replaced_or_added`.
- [x] 1.4 Seven skills. Verify: reading against the best practices; `openspec validate sharpen-rule-writing --strict`.
- [x] 1.5 Skill `yaar-rule-check`, called by five skills. Verify: `SetupCommandTests.Setup_installs_skills_and_writes_settings_and_project`.
- [x] 1.6 Back to draft: `yaar gym release --status draft`, used by `yaar-rule-check`; red stops release and batch. Verify: `GymReleaseTests.A_running_rule_can_always_go_back_to_draft`.
- [x] 1.7 Docs: `docs/manual/06-rules.md`, `docs/manual/07-gym.md`, `docs/manual/13-command-line.md`, `docs/manual/15-reference.md`, `docs/rules.md`, `docs/gym.md`, decision 128, roadmap. Verify: `build/check-docs.py`.
