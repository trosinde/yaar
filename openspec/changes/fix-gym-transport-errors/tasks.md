# Tasks: fix-gym-transport-errors

- [x] 1.1 `ModelUnavailableException`, retries, `unavailable` runs, `Describe`. Verify: `GymMeasureTests.Server_error_is_retried_and_the_run_counts`, `Wrong_key_is_not_retried`, `Invalid_answer_is_a_miss_of_the_model`, `Describe_names_the_cause`.
- [x] 1.2 Incomplete model: no proposal, view, result file, early stop only when unreachable. Verify: `GymMeasureTests.Model_that_cannot_be_reached_is_incomplete_not_failed`, `Unreachable_model_stops_and_the_next_one_is_measured`.
- [x] 1.3 Release refuses an incomplete measurement. Verify: `GymResultsTests.Release_refused_when_runs_could_not_reach_the_model`.
- [x] 1.4 Docs, decision 35. Verify: review in the pull request.
- [ ] 2.1 The owner measures API-006 again. Verify: a failing connection shows `×` with its cause and "incomplete", not "gate 1 failed".
