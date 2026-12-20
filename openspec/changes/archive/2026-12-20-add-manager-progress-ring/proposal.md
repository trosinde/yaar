# Proposal: add-manager-progress-ring

## Why
Owner feedback on `add-manager-progress`: the jobs list is good, but long work should be visible in the window itself
with the usual controls – a ring ("donut") and progress bars – and a click on the ring should lead to the jobs list.
Common guidance for progress indicators: show the amount done whenever it is known and switch from "running" to an
amount as soon as it is known; one indicator for several related tasks; do not move or resize it while it runs; show
it only for waits longer than a moment.

## What Changes
- **Ring in the header** of every page: one ring for all running jobs, filled by the part done when every running job
  knows it, spinning otherwise; next to it "2 running · 45 %". It appears after one second (no flicker for short
  jobs), keeps its place and size, and opens the jobs list on click. "1 failed" stays visible until "Clear done".
- **Amount done per job**: review run (pull requests and rules of the current one), automatic run, measurement
  (calls), update (download percentage). The jobs list shows a bar per job.
- **Bars on the pages**: "Run review" and the measurement card in the gym show a filled bar with the same amount.
- The thin running bar over the pages is replaced by the ring (decision 55, supersedes that part of decision 52).
- Application layer: `ReviewWorkflow.Run` and `AutomationService.Run` report a `ReviewStep` (pull request, its place
  in the run, rules done) instead of a text; the text stays available.

## Capabilities

### New Capabilities
- `manager-progress-ring`: ring, amounts per job, bars on the pages.

### Modified Capabilities
_None._ The jobs list of `add-manager-progress` stays.

## Impact
- Code: `src/Yaar.Application/ReviewWorkflow.cs`, `AutomationService.cs`, `src/Yaar.Manager.Core` (jobs, pages),
  `src/Yaar.Manager` (ring control, header, pages).
- Tests: application (steps with amounts), manager (amounts and the ring's state).
