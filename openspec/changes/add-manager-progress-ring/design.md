# Design: add-manager-progress-ring

## Context
Jobs report a step text through `IProgress<string>` (`add-manager-progress`). The window shows "<n> running" and a
thin indeterminate bar.

## Decisions

### D1 Amount done per job
The work of a job gets a `JobReporter` (still an `IProgress<string>`): `Report(text)` changes the step and keeps the
amount; `Report(text, fraction)` sets both. A job without an amount is "running" (spinning). `JobRegistry.Fraction`
is the mean of the running jobs when all of them have an amount, else none.

### D2 Review steps
`ReviewStep(PullRequest, Index, Count, Progress)`: Index pull requests of Count are done; `Progress` is the review
progress of the current one. `Fraction = (Index + rulesDone / rulesTotal) / Count`; fetching counts as 0 rules.
`Text` is the step text of `add-manager-progress`. The automatic run sets Index and Count over all open pull requests
of the project.

### D3 Ring
A WPF control `ProgressRing`: track circle, arc for the amount (`ArcSegment`), spinning quarter arc without an
amount. In the header right of the page title area, 22 px, with "2 running · 45 %" next to it; appears with a fade
after one second, opens the jobs list on click. Pages use the standard `ProgressBar` with `Value` 0–1.

## Risks / Trade-offs
- Amounts of reviews are per rule, not per token; a slow rule holds the bar. Good enough: rules are many and similar.
