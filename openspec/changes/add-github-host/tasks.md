# Tasks: add-github-host

Order: 1 first (it can change the design), then 2 to 6; each group leaves the product working. Azure DevOps keeps its behaviour.

## 1. Check on a test repository (owner)
- [ ] 1.1 Register the YAAR GitHub App on github.com (device flow on; contents read, pull requests read and write, metadata read). Put
  only the public client id into the code. Verify: device sign-in with `yaar login github` returns a token; no secret in the repo.
- [ ] 1.2 Answer the two questions under "Open" in `design.md` and write the answers into it. Verify: answers with status codes in the design.

## 2. Core
- [ ] 2.1 `IPullRequestHost`; `AzureDevOpsHost` implements it, callers use the interface. Verify: every existing test stays green unchanged.
- [ ] 2.2 `GitHubRepo.Parse` and the stored platform and server per project. Verify: theory with https, `.git`, upper case, credentials in
  the address (refused), Azure DevOps addresses.
- [ ] 2.3 `GitHubHost`: open and completed pull requests, one pull request, branches, signed-in person, permission of a person, pages of 100.
  Verify: tests with recorded synthetic answers and a fake handler.
- [ ] 2.4 `GitHubHost.PostReviewAsync`: one review, one comment per finding, event "request changes" or "comment"; already posted findings
  left out. Verify: tests for both events, for the own pull request (sent as comment) and for "already posted".
- [ ] 2.5 Device sign-in (`GitHubDeviceLogin`): code, polling, slow down, expired, denied. Verify: tests with a fake handler.

## 3. Application layer
- [ ] 3.1 Blocking severities per project, default `critical`, `major`; review event from them. Verify: `FindingDecisionsTests` for the four
  scenarios of "Blocking per severity".
- [ ] 3.2 Findings only for the change: outside place moved to the causing changed line with the affected place in the text; without a
  causing line dropped. Verify: `ReviewServiceTests` for both scenarios of "Findings only for the change".
- [ ] 3.3 Automatic reviews by write access. Verify: `AutomationServiceTests` – author with `write` reviewed, author with `read` and fork
  author skipped and marked "waits for you".
- [ ] 3.4 Token per server, git access limited to the host; `refs/pull/<n>/head` into the cache. Verify: test that the GitHub token is in no
  request and no git environment for Azure DevOps and the other way round; test with a local repository holding `refs/pull/7/head`.
- [ ] 3.5 Gym baselines from GitHub. Verify: `GymServiceTests` with a fake GitHub host.

## 4. Screens
- [ ] 4.1 Wizard steps "Repository", "Sign in", "Access check", "Blocking", "Automatic reviews" in the manager. Verify: view model tests for
  every scenario of the setup spec.
- [ ] 4.2 Project settings: blocking dialog for GitHub projects. Verify: view model test, settings saved and reloaded.
- [ ] 4.3 Pull requests: column "Automatic", filter "Waits for you", button "Review now"; dialog "Send as one review". Verify: view model tests.
- [ ] 4.4 Command line: `yaar projects add` asks the same steps; `yaar login github`. Verify: `ProjectDialog` tests.
- [ ] 4.5 UI guideline: new screens listed in section 7 of `docs/design/ui-guideline.md`. Verify: `DesignGuidelineTests` green.

## 5. Docs
- [ ] 5.1 Manual: setup of a GitHub project, sign-in, blocking, automatic reviews, troubleshooting; README; `docs/architecture.md` (platform
  layer); decision row. Verify: `build/check-docs.py` in CI.

## 6. Acceptance (owner)
- [ ] 6.1 On the test repository: set up, review two pull requests, send one review that blocks and one that comments, own pull request sent
  as comment, pull request of an account without write access skipped by the schedule. Verify: the reviews on GitHub; a second run sends
  nothing twice.
