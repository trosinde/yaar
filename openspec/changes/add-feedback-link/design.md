# Design: add-feedback-link

## Risk the owner named (2026-12-21)
The repository is public. If people paste logs or error messages into an issue, project data becomes public: names of
projects, repositories and people, addresses of Azure DevOps, file paths, pull request numbers, sometimes text from git
or Azure DevOps. Today's logs are meant to hold only IDs, project names, PR numbers, rule IDs, paths, costs and times –
no code, finding text, comments or secrets – but this has not been checked against the code, and error messages of git
or Azure DevOps can bring addresses and file names with them. The audit log of YAAR Web holds account names.

So: **no log file ever goes into an issue as it is.** Before this change is built, the logs are checked against the code
(task 1).

## What an error report may carry
Goal: the owner sees where it failed, not at whom.

| Allowed | Example |
|---|---|
| YAAR version and client | `YAAR Manager 1.2.0`, `YAAR Web 1.2.0`, `yaar 1.2.0` |
| Operating system or container | `Windows 11 23H2`, `container linux-x64` |
| Page and step | `Train › New rules · Find candidates · package 3 of 5` |
| Kind of error with its code | `HttpRequestException 401`, `git exit 128`, `timeout after 120 s` |
| Stack trace | only frames of YAAR's own types and methods (`Yaar.*`), without file paths and line arguments |
| Counts | number of rules, pull requests, models in the run |

Replaced by placeholders before anything is shown: project, repository and organisation names, URLs and host names,
e-mail addresses and account names, file paths, branch names, pull request and work item numbers, rule IDs of the
person's own rule repository, model endpoint addresses, anything that looks like a key or token. Free text of exception
messages from git, Azure DevOps or the model endpoint is dropped, only its kind and code stay.

The person always sees the whole text in the browser before sending and can delete any part.

## Open for the owner
- Whether YAAR Web shows "Feedback" to reviewers or only to admins.
