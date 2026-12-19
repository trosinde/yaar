# Design: add-manager-review

## Context
`ReviewService` already lists pull requests, plans, runs, saves, builds the overview, shows code excerpts, posts
(`Apply`), turns wrong findings into cases (`FalsePositive`) and missed problems into cases (`Missed`). Missing are the
decisions per finding and a workflow over several pull requests for the manager.

## Decisions

### D1 Triage decisions
`TriageStore` keeps one JSON file per pull request next to the saved review (`<repo key>-pr<n>-triage.json`):
decision (post, wrong, skip), optional reason, time, and the finding's key (source commit, rule, file, line). A
decision belongs to the source commit it was made on; after a new review of a changed pull request the findings are
undecided again. Only ids, file paths, line numbers and the reason are stored – never code or finding text.

### D2 ReviewWorkflow
`ReviewWorkflow` (application layer) wraps `ReviewService` for one project: pull request rows (last review, changed
since, findings, undecided), `Run` over several pull requests with skip-unchanged and cancellation, the queue of
undecided findings (severity, then level, then pull request and number), `Decide` (post → `Apply`, wrong →
`FalsePositive`, skip; each recorded), excerpts, overview, missed problems, the pull request URL in Azure DevOps.

### D3 Last filters
Category and status of the last run are kept per project in `manager.json` (window state, decision 48 D7); "Run
review now" uses them without asking.

### D4 Pages
Pages load in the background (decision 52). Runs and posting are jobs. The queue loads the next excerpt in the
background while the current finding is shown.

## Risks / Trade-offs
- Posting needs the user's Azure DevOps access; a failure leaves the finding undecided and shows the reason.
- The overview matrix is shown as text tables per category (as on the command line); the HTML page of the overview
  opens in the browser for the comfortable view.
