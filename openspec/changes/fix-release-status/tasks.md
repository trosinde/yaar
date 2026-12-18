# Tasks: fix-release-status

- [x] 1.1 Fingerprint in result files and staleness by fingerprint (D1). Verify: `GymResultsTests.Changing_only_release_fields_keeps_the_measurement_current`, `Fingerprint_ignores_release_fields_and_line_endings_only`, `Result_older_than_the_rule_is_stale`.
- [x] 1.2 Older result files skip release commits (D2). Verify: `GymReleaseTests.Old_result_without_fingerprint_ignores_release_commits`.
- [x] 1.3 Demotion (D3). Verify: `GymReleaseTests.Released_rule_can_always_go_back_to_observe`, `Release_as_observe_then_released_needs_no_new_measurement`.
- [ ] 2.1 The owner sets API-001 back to observe. Verify: done without measuring.
