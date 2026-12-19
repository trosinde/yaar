# Tasks: add-rule-discovery

- [x] 1.1 Thread author, date and kind from Azure DevOps. Verify: `ReviewCommentsTests.Threads_carry_author_date_and_whether_a_person_wrote_them`.
- [x] 1.2 `ReviewComments`: reviewers and collect with the filters. Verify: `ReviewCommentsTests` (reviewers, collect, short remarks).
- [x] 1.3 `yade.json` `discovery` and `RuleConfigFile.WriteDiscoveryReviewers`. Verify: `DiscoveryServiceTests.Chosen_reviewers_are_kept_in_yade_json`.
- [x] 1.4 `DiscoveryService`: scan, collect, since last, local file without names, estimate. Verify: `DiscoveryServiceTests`.
- [x] 1.5 `yade rules discover reviewers|collect`, `--project`. Verify: CI build; owner against his server (does Azure DevOps Server deliver author and state per thread).
- [x] 1.6 Manager Train › New rules. Verify: `TrainPagesTests.New_rules_scan_lists_reviewers_and_a_tick_saves_them_in_yade_json`, `ShellTests.New_rules_page_scans_by_itself_and_stays_usable_without_azure_devops`; owner counts the clicks (first time 3 plus ticks, then 3).
- [x] 1.7 Skill `yade-rule-discovery`, installed by setup. Verify: `SetupCommandTests`; owner runs it once in OpenCode on a real repository.
- [x] 1.8 Decision 64, roadmap, manual chapters 04, 06, 13. Verify: review in the pull request.
