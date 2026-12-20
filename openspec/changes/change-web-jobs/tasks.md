# Tasks: change-web-jobs

- [x] 1.1 One queue per project, three at once. Verify: `WebAppTests.One_job_per_project_runs_and_a_busy_project_stops_no_other`.
- [x] 1.2 Jobs in the database, read at the start. Verify: `WebAppTests.After_a_restart_waiting_jobs_wait_again_and_the_interrupted_one_is_named`, `SchemaUpgradeTests.A_phase_one_database_gets_the_new_table_and_column`.
- [x] 2.1 Train asks no server; a job does. Verify: `WebRulePublishTests.The_state_changes_only_when_a_job_asked_the_server`, end-to-end `GymTests`.
- [x] 3.1 Decision 105, roadmap row 13m, manual chapter 16. Verify: docs check in CI.
