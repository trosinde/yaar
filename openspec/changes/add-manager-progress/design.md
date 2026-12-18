# Design: add-manager-progress

## Context
`JobRegistry.Run(name, (progress, token) => …)` already hands every job an `IProgress<string>` and a token, but almost
no job uses them. The window shows only the number of running jobs and a thin bar.

## Decisions

### D1 Job
A job gets a start time, a step (the last progress text), an error, and `CanStop` (set by the caller when its work
honours the token). `Stop` cancels the token. Done jobs stay in the list with "done", "failed" or "stopped" until
"Clear done"; the sidebar shows "<n> running" and "<n> failed".

### D2 Review progress
`Reviewer.ReviewAsync` takes an optional `IProgress<ReviewProgress>`: `Fetching` before the repository is fetched,
then `Rules (done, total)` after each rule with matching files. `ReviewService.Run` passes progress and the token
through. `ReviewWorkflow.Run` gets `IProgress<string>? steps` and reports "#<n> · fetching the repository …" and
"#<n> · <done> of <total> rules". A stop during a pull request ends the run; reviews saved before stay.

### D3 Steps of the other jobs
Measurement: the progress line of the page is also the job's step. Release: "committing …", then "pushing …". Update:
the updater reports the download percentage; the update runs as a job registered after the wait for other jobs.
Model check and sign-in: "waiting for the sign-in …" while the code is shown.

### D4 OpenCode start
`OpenCodeLauncher.OpenAsync` finds OpenCode on the thread pool; clipboard and start stay on the UI thread. The
commands become async commands, so a second click waits.

## Risks / Trade-offs
- Progress texts are posted to the UI thread; many rules finishing at once post many texts. The texts are short and
  only the last one is shown.
