# Tasks: add-web-review

## 1. Application layer
- [x] 1.1 `ProjectWorkspace`: rules, models, open pull requests, review, saved reviews, post, false positive (D1, D2). Verify: `ProjectWorkspaceTests`.
- [x] 1.2 `GitRunner.Environment` and the access header of the project's token. Verify: `ProjectWorkspaceTests.Git_gets_the_token_as_access_header`; existing git tests unchanged.

## 2. Web
- [x] 2.1 Jobs queue and page (D3). Verify: end-to-end `ReviewTests` (job ends "done").
- [x] 2.2 Start only for admins, refused on the server (D4). Verify: `PermissionsTests`, end-to-end `ReviewTests` (reviewer has no button).
- [x] 2.3 Scheduled reviews skip unchanged pull requests (D5). Verify: `ProjectWorkspaceTests.A_new_commit_needs_a_new_review`.
- [x] 2.4 Decisions, To do count (D6). Verify: end-to-end `ReviewTests` (posted, wrong).
- [x] 2.5 Schema upgrade of a phase 1 database (D7). Verify: `SchemaUpgradeTests`.
- [x] 2.6 UI guideline: new pages listed. Verify: `WebDesignTests`.

## 3. End-to-end
- [x] 3.1 Fake services, test repositories, stage "review" in CI (D8). Verify: CI job "Web end-to-end (Linux)" green.
- [ ] 3.2 Owner reviews a real pull request of his project in the company network. Verify: owner confirms.

## 4. Docs
- [x] 4.1 Decision 82, roadmap 13b, manual chapter 16. Verify: `ManualTests`, docs check in CI.
