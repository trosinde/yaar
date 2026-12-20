# Design: add-github-host

## What the owner prepares
1. A **test repository** on GitHub, private, with synthetic code only (`demo/` is a start) and two open pull requests: one whose code breaks
   a demo rule on a changed line, one whose finding lies outside the changed lines.
2. A **fine-grained personal access token** for this repository only: Contents read, Pull requests read and write. It goes into the
   variable or the settings of YAAR, never into the repository, a test or a chat.

## Decisions
- **D1 One interface, two clients.** `IPullRequestHost` in `Yaar.Core` holds what the review needs: open and completed pull requests, one pull
  request, threads, post, close a thread, signed-in person, branches. `AzureDevOpsHost` implements it unchanged, `GitHubHost` is new.
  Workflows in `Yaar.Application` know only the interface (decision 43).
- **D2 Choice, set from the address.** Setup shows "Azure DevOps" or "GitHub" and picks it from the address (`github.com/<owner>/<name>` is GitHub). The
  choice is stored with the project, so a server whose address says nothing, such as GitHub Enterprise, can follow later. Projects without a stored choice
  go by their address; nobody has to edit an existing project.
- **D3 Sign-in.** `YAAR_GITHUB_TOKEN`, else the token stored for the project in the credential store (manager, command line) or encrypted in
  the database (YAAR Web). The GitHub Copilot sign-in is never used for it: it is the license of a person with other rights.
- **D4 Comment on a line.** GitHub takes a review comment only on lines of the diff. A finding outside of it is posted as a comment on the pull
  request with file and line in the first line. The marker that tells YAAR's comments apart stays the same.
- **D5 Withdraw.** Answer, then resolve the conversation. Resolving needs GraphQL. When the token may not do it, the answer stays and the
  message says that the conversation is still open.
- **D6 Source commit.** `refs/pull/<number>/head` of the target repository, so pull requests from forks work without access to the fork.
- **D7 Strangers cost nothing.** On a public repository anybody can open a pull request. Automatic reviews (schedule, later webhook) take only
  those of owners, members and collaborators; by hand every one can be reviewed.
- **D8 git access in YAAR Web**: the header is limited to the host of the repository, so a GitHub token never goes to Azure DevOps and the
  other way round.
- **D9 Limits.** When GitHub says "too many requests", YAAR waits as long as GitHub names, at most one minute, else it shows the message with the
  time.

## To check first, on the test repository (task 1)
- Does the fine-grained token suffice to resolve a conversation, or does that need more rights?
- What does GitHub answer for a comment on an unchanged line?
- Does `refs/pull/<number>/head` work with the bare clone without file contents of the repository cache?

## Setup
| Where | Today | Then |
|---|---|---|
| `yaar projects add`, first start | "Azure DevOps repository URL" | "Repository URL", then "Azure DevOps or GitHub" with the recognised one as default; on GitHub without a token: asks for it hidden, names the two rights, tests it |
| Manager, project form | field and test for Azure DevOps | same fields and the choice "Azure DevOps / GitHub", set from the address; "GitHub token" appears with "stored" or "missing" |
| YAAR Web, Admin › Settings | card "Azure DevOps" with token | card "Code host" with the choice and the token it needs; mixed hosts for code and rules show both |
| Settings export | Azure DevOps token optional | GitHub token optional in the same way, off by default |
