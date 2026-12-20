# Tasks: fix-incomplete-pull-requests

- [x] 1.1 Lenient parsing with clone URL fallback and named errors (D1). Verify: `AzureDevOpsTests.Pull_request_without_merge_commits_is_listed`, `AzureDevOpsTests.Missing_target_branch_is_named`.
- [x] 1.2 Access check accepts the URL when only the pull request list fails (D2). Verify: `ProjectDialogTests.Repository_is_accepted_when_pull_requests_fail`.
- [x] 1.3 Review stops before the cache when merge commits are missing (D3). Verify: `ReviewerTests.Pull_request_without_merge_commits_stops`.
- [ ] 2.1 The owner runs `yade projects edit` against the real server. Verify: owner confirms the URL is accepted.
