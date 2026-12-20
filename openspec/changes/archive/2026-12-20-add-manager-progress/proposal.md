# Proposal: add-manager-progress

## Why
Check of all use cases and clicks of the manager for long-running work (owner request after phase 3), with what the
command line taught: a review of one pull request fetches the repository and calls a model per rule and can take
minutes; a measurement reports calls done and time left; sync, release with push and the update download talk to
servers. Today the manager runs all of this off the UI thread (decision 52), but:
- the jobs show only "<n> running": no names, no current step, no stop, and a job that fails after the user moved on
  leaves no trace in the window;
- a review run reports nothing while a pull request is reviewed and can only be stopped between pull requests;
- the update download shows no progress;
- "Improve in OpenCode" and "Add cases" look for OpenCode (installed programs, `PATH`) on the UI thread.

## What Changes
- **Jobs list**: "<n> running" (and "<n> failed") opens a list of the jobs with name, start time, current step,
  error, "Stop" for jobs that can stop, and "Clear done".
- **Steps of long jobs**: review ("#12 · fetching the repository …", "#12 · 3 of 9 rules"), measurement
  ("12 / 40 calls · about 2 min left", cache messages), release ("committing …", "pushing …"), update
  ("downloading 45 %", "installing …"), model check ("waiting for the sign-in …").
- **Stop inside a pull request**: the review run passes the stop to the model calls of the current pull request.
- **OpenCode start** finds OpenCode in the background.
- Application and core: `Reviewer` and `ReviewService.Run` report progress and take a cancellation token;
  `ReviewWorkflow.Run` turns them into step texts.

## Capabilities

### New Capabilities
- `manager-progress`: jobs list, step texts, stop, background start of OpenCode.

### Modified Capabilities
_None._ The command line output stays as it is.

## Impact
- Code: `src/Yaar.Core/Review/Reviewer.cs`, `src/Yaar.Application/ReviewService.cs`, `ReviewWorkflow.cs`,
  `src/Yaar.Manager.Core` (jobs, pages), `src/Yaar.Manager` (jobs list, updater).
- Tests: core (progress and cancel of a review), application (step texts), manager (jobs list, stop, steps).
