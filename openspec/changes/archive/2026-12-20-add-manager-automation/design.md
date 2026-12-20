# Design: add-manager-automation

## Context
`ReviewWorkflow` (phase 3) reviews pull requests, keeps triage decisions and posts with the check that the pull
request did not change. Automation reuses it; nothing new is posted that the queue could not post.

## Decisions

### D1 Posting per author
`PostingStore` keeps `posting.json`: the default (Ask), one entry per author display name as Azure DevOps reports it
(Allow, Ask, Block), and the last post per author (time, pull request). Local to the user (decision 18); the rule
repository decides which rules are released.

### D2 Automatic run
`AutomationService.Run(project, options, steps, cancel)`: open pull requests into the target branch, one after the
other through `ReviewWorkflow.Run` with skip-unchanged. Before each pull request the cost spent so far is compared
with the budget; once reached, the rest is "left for the next run". Afterwards for each undecided finding of the
reviewed pull requests: status released and author Allow → `Decide(Post, "automatic: Allow for <author>")`; released
and Block → `Decide(Skip, "automatic: Block for <author>")`; else nothing. A refused post (pull request changed) is
counted, not thrown. The result counts reviewed, skipped, left, posted, blocked, waiting, new critical/major and cost.

### D3 Schedule
One task per time in the Windows task scheduler, named `YAAR scheduled review HH-mm`, weekly Monday to Friday, action
`"<manager exe>" --run-scheduled`, created with `schtasks.exe` for the current user (no admin rights). Saving the
settings replaces the tasks; switching the schedule off deletes them. Behind `IScheduledTasks`; the Windows
implementation lives in `Yaar.Manager`.

### D4 Controller
`AutomationController` (Manager.Core) runs all projects one after the other as one stoppable job; a second start while
one runs is ignored with a log line. `Tick(now)` is called every minute by the window's timer: polling when the
interval has passed since the last run, statistics once a day after the given time. Paused → no run (a scheduled
start is logged and skipped). The scheduled start arrives from the single-instance pipe (message 2) or, when no
manager runs, from the command line of the new one, which then starts in the tray.

### D5 Settings and notifications
`ManagerSettings.Automation` keeps schedule, times, rules (observe + released or released only), budget,
skip-unchanged, statistics time, polling interval, paused and the two notification switches. `INotifier` shows a tray
notification with an action; the WPF implementation uses the tray balloon and opens the finding queue on click.

## Risks / Trade-offs
- Posting by itself under the user's name: only released findings, only for authors set to Allow, and the same
  unchanged check as the queue. Default for everyone is Ask.
- The budget is checked between pull requests, so one pull request can go over it.
