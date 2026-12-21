# Proposal: add-github-host

**Status: planned.** Replaces the earlier version of this change completely (owner, 21.12.2026). Concept of the owner:
"YAAR – Konzept GitHub-Anbindung" (21.12.2026).

## Why
YAAR reads and comments pull requests only in Azure DevOps. The repository of YAAR itself and many others are on GitHub, so their
pull requests cannot be reviewed, and the gym cannot use them as baselines.

## What Changes
- **A platform layer in `Yaar.Core`**: the review, the gym and the manager talk to one interface for code and pull requests;
  Azure DevOps and GitHub are two adapters behind it. Further platforms that work the same way are added as further adapters.
- **GitHub.com**: pull requests are listed, reviewed and decided on like those of Azure DevOps. The server address is stored per
  project; it is `https://github.com` unless changed. GitHub Enterprise Server stays open (see "Not in this change").
- **Sign-in in the browser, like the GitHub command line**: YAAR shows a code, the user confirms it once on GitHub, YAAR keeps the
  token in the credential store. No hand-made token.
- **One review instead of single comments**: all confirmed findings of a pull request go out as one GitHub review, each finding as a
  comment on its line, Severity and Level at the start, the rule linked.
- **Blocking per severity**: a dialog in the project settings (GitHub projects only) sets per severity – `critical`, `major`,
  `minor` – whether it blocks. A review with a blocking finding requests changes, otherwise it comments. Default: `critical` and
  `major` block.
- **Findings only for the change**: old violations in untouched code are not reported. When the change breaks something outside
  the changed lines, the comment sits on the changed line that causes it and names the affected place.
- **Automatic reviews only for authors with write access**: scheduled runs review pull requests whose author can push to the
  repository; all others wait until the user starts the review by hand.
- **Gym with GitHub**: baseline pull requests and their review comments can come from GitHub.
- **Repository cache**: the same cache with `git worktree` per pull request state, signed in with the GitHub sign-in.

## Not in this change
- **GitHub Enterprise Server**: only prepared by the server address per project. Not built and not tested: no server to verify
  against. The sign-in app on such a server, the needed server version and the behaviour of its interfaces are open.

## Impact
- Code: `Yaar.Core` (platform interface, GitHub adapter, device sign-in), `Yaar.Application` (`ReviewService`, `FindingDecisions`,
  `AutomationService`, `ProjectService`, `ConnectionCheckService`, `SetupService`, gym baselines), clients only input and output.
- Screens (decision 65), following the boards of the design canvas "YAAR GitHub-Anbindung – UI-Design" (21.12.2026):
  - New project wizard: "1 · Repository", "2 · Sign in with GitHub", "3 · Access check", "4 · Blocking per severity",
    "5 · Automatic reviews".
  - Pull requests: column "Automatic", filter "Waits for you", button "Review now" (board "Pull requests · who waits for you").
  - Sending: dialog "Send as one review" (board "Send as one review").
- Azure DevOps behaves as before.
