# Tasks: add-github-host

Order: 1 first, because it can change the design. Then 2 to 5; each group leaves the product working.

## 1. Check the assumptions (owner, test repository)
- [ ] 1.1 Answer the three questions under "To check first" and write the answers into `design.md`. Verify: the answers with status codes are in the design; no token, no real address.

## 2. Core
- [ ] 2.1 `IPullRequestHost`; `AzureDevOpsHost` implements it, callers use the interface. Verify: every existing test stays green unchanged.
- [ ] 2.2 `GitHubRepo.Parse`, the stored choice and its default from the address. Verify: theory with https, `.git`, ssh, upper case, credentials in the address (refused), Azure DevOps addresses.
- [ ] 2.3 `GitHubHost`: open, completed, one pull request, branches, signed-in person, pages of 100. Verify: tests with recorded synthetic answers and a fake handler.
- [ ] 2.4 Threads, post on a line and outside the diff, withdraw. Verify: tests for both places, for a refused resolve and for "already posted" (`FindingDecisionsTests` run against both hosts).
- [ ] 2.5 Too many requests. Verify: test with a wait time and one above a minute.

## 3. Application layer
- [ ] 3.1 Token from variable, credential store or project; git access limited to the host. Verify: test that a GitHub token is in no request and no git environment for Azure DevOps, and the other way round.
- [ ] 3.2 Review of a pull request from a fork. Verify: test with a local repository that has `refs/pull/7/head`.
- [ ] 3.3 Automatic reviews skip pull requests of strangers. Verify: `AutomationServiceTests`, `ReviewScheduler` through the end-to-end test.

## 4. Setup
- [ ] 4.1 Guided project setup asks for the GitHub token. Verify: `ProjectDialog` tests for GitHub with and without token, and a refused token.
- [ ] 4.2 Project form of the manager. Verify: view model tests, `DesignGuidelineTests`.
- [ ] 4.3 Project settings of YAAR Web, connection test per host; new column for the token through `SchemaUpgrade`. Verify: `SchemaUpgradeTests` from an old database, `WebAppTests` (stored encrypted, never shown), end-to-end with a fake GitHub.
- [ ] 4.4 Settings export and import. Verify: the token is in the file only when chosen.

## 5. Docs and acceptance
- [ ] 5.1 Manual: setup, YAAR Web, reference (`YAAR_GITHUB_TOKEN`), troubleshooting; README; `docs/architecture.md`; decision row. Verify: docs check in CI.
- [ ] 5.2 Acceptance on the test repository (owner): set up, review both pull requests, post, withdraw, mark one as wrong. Verify: the comments on GitHub; a second run posts nothing twice.
