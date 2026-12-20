# Tasks: fix-cache-limits

- [x] 1.1 Size limit reaches clones. Verify: `CacheMaintenanceTests.Size_limit_removes_clones_too_when_worktrees_are_not_enough`, `Size_limit_keeps_the_clone_of_a_worktree_in_use`.
- [x] 1.2 Daily clean-up in YAAR Web. Verify: `ProjectFolderTests.The_daily_clean_up_touches_only_folders_of_deleted_projects`; the container log of the end-to-end tests shows no error.
- [x] 2.1 Deleting a project stops its jobs and removes its folder. Verify: `ProjectFolderTests`, `WebAppTests.A_deleted_project_leaves_no_files_for_the_next_one_of_the_same_name`.
- [x] 3.1 Decision 101, roadmap row 13i, `docs/repo-cache.md`, manual chapter 16. Verify: docs check in CI.
