# Design: add-github-host

## Decisions
- **D1 One platform interface, two adapters.** `IPullRequestHost` in `Yaar.Core` holds what review, gym and manager need: list open
  and completed pull requests, one pull request, its diff state, threads and review comments, branches, signed-in person, write
  access of a person, post one review, close a thread. `AzureDevOpsHost` implements it without change in behaviour; `GitHubHost` is
  new. Workflows in `Yaar.Application` know only the interface (decision 43). A further platform is a further adapter.
- **D2 Platform and server per project.** The project stores its platform (`azure-devops` | `github`) and, for GitHub, the server
  address, default `https://github.com`. The wizard sets the platform from the address and shows it as a choice. Enterprise Server is
  not offered yet: "Change server" stays disabled with the mark "Enterprise Server · later".
- **D3 Sign-in by device code.** YAAR is registered once as a GitHub App on github.com; its public client id ships with YAAR, no
  secret. The wizard asks GitHub for a device code, shows it, opens `github.com/login/device`, polls until approved or expired, and
  stores the user token in the credential store of the computer (manager, command line). The token is used only for the stored
  server. The GitHub Copilot sign-in is never used to read repositories. Permissions of the app: contents read, pull requests read
  and write, metadata read (needed to read a person's permission). "Expire user authorization tokens" is off: YAAR holds no client
  secret, so it could not refresh an expiring token. Registration step by step: `docs/github-app.md`.
- **D4 One review per sending.** All findings the user confirmed for a pull request go out in one call that creates a review with one
  comment per finding on its line. The author gets one notification. A finding already in the pull request is not sent again.
- **D5 Blocking per severity.** The project stores the set of blocking severities, default `critical`, `major`. The review event is
  "request changes" when at least one finding of a blocking severity is sent, else "comment".
  - GitHub refuses "request changes" on one's own pull request. YAAR then sends the same review as "comment" and says that it did
    not block.
  - Blocking only stops a merge when a branch rule of the target branch requires an approved review. The access check reads it and
    warns; YAAR never changes repository settings.
- **D6 Findings only for the change.** The reviewer reports only findings caused by the change. A finding about a place outside the
  changed lines is placed on the changed line that causes it; its text names the affected file and line. A finding without a
  causing changed line is dropped. GitHub accepts review comments only on lines of the diff, so nothing else is ever posted.
- **D7 Automatic reviews by write access.** Scheduled runs (manager automation, later the tray) review a pull request only when its
  author has `admin`, `maintain` or `write` permission on the repository, read from GitHub at run time. Others are listed as
  "waits for you" and are reviewed only by hand. Nothing to maintain in YAAR.
- **D8 Pull request state.** The repository cache fetches `refs/pull/<number>/head` of the target repository into the cache and makes
  a `git worktree` of it, so pull requests from forks work without access to the fork. git signs in with the GitHub token, limited to
  the host of the repository.
- **D9 Gym baselines.** The gym reads completed pull requests and their review comments through the same interface, so a baseline
  can come from GitHub as from Azure DevOps.

## Access check (wizard step 3)
| Line | How | Stops the save |
|---|---|---|
| "Repository reachable" | read the repository | yes |
| "Code readable" | read the default branch | yes |
| "Pull requests readable" | list open pull requests into the target branch | yes |
| "Reviews can be posted" | permission of the signed-in person is at least `write` or the repository allows reviews from them; nothing is posted | yes |
| "Rule repository" | load rules | yes |
| "Blocking has no effect yet" | branch rule of the target branch without required approvals | no, warning only |

## Open
- GitHub Enterprise Server (see proposal).
- Verify on a test repository before task 3: the answer of GitHub to "request changes" on one's own pull request, and the scopes a
  device-code user token of the app gets.
