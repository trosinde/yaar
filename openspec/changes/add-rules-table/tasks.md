# Tasks: add-rules-table

- [x] 1.1 `--table` grouped and numbered, `--active`, unknown options rejected (D1, D2). Verify: `ProjectsCommandTests.Rules_list_as_table_grouped_and_numbered`, `Rules_list_active_keeps_only_rules_in_review`, `Rules_list_rejects_unknown_option`.
- [x] 1.2 Plain output unchanged. Verify: `ProjectsCommandTests.Rules_list_shows_status_cases_and_next_step`.
- [x] 1.3 Skill `yade-rules`, review and gym skills, `docs/review.md` (D3). Verify: `SetupCommandTests` (yade-rules installed), review in the pull request.
- [ ] 2.1 The owner asks OpenCode for the active rules of a real project. Verify: owner sees the table unchanged.
