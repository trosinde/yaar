# Tasks: explain-false-positives

- [x] 1.1 Feedback files with `finding` and `reason`, read by the gym (D1). Verify: `AddCaseTests.Feedback_is_a_file_of_its_own_per_decision_and_counts_as_a_case`, `Broken_feedback_names_its_file`.
- [x] 1.2 Comment field, saving, publishing in the background, rule detail (D2, D3). Verify: `ReviewPagesTests.Wrong_finding_becomes_a_good_case_and_offers_to_measure_again`, `ReviewWorkflowTests.Wrong_finding_becomes_a_good_case_and_missed_problem_a_bad_case`.
- [x] 1.3 `--reason` on the command line. Verify: `ReviewCommandTests.False_positive_becomes_a_good_case`.
- [x] 1.4 Skills, decision 73, manual chapters 08, 13, 15, gym.md, review.md. Verify: `ManualTests`, docs check in CI.
- [ ] 1.5 Owner marks a finding wrong on his server: the file arrives on the rule branch. Verify: owner confirms.
