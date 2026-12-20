# Tasks: add-git-timeout

- [x] 1.1 Time limit, stop and setting in `GitRunner`. Verify: `GitRunnerTests.A_command_that_hangs_is_ended_at_the_time_limit`, `A_stop_ends_a_command_that_waits_for_the_server_and_starts_no_other`, `A_stop_lets_a_command_that_changes_a_folder_finish`.
- [x] 1.2 Setting read from `YAAR_GIT_TIMEOUT`, passed through Docker Compose. Verify: `GitRunnerTests.The_time_limit_comes_from_the_environment`.
- [x] 2.1 `ReviewJobs.Stop`, reaching git, models and the queue. Verify: `WebAppTests.A_job_that_waits_is_stopped_once_and_the_pull_request_can_be_started_again`.
- [x] 2.2 "Stop" on the page Jobs, only for admins of the project. Verify: `WebDesignTests`; end-to-end review test opens the page.
- [x] 3.1 Decision 99, roadmap row 13g, manual chapters 15 and 16. Verify: docs check in CI (`build/check-docs.py`).
