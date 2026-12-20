# Proposal: add-report-fixed-before-merge

## Why
The quality report shows "Fixed before merge" as "–" because YADE keeps only the latest review of a pull request. The concept
counts a finding only when it is fixed ("effect, not hits", board "Abdeckung und Lücken", priority 1). Gap A2 of the
reconciliation of plan and software (owner, 20.12.2026).

## What Changes
- Reviews are kept per pull request and source commit in `reviews/history/<repository>-pr<id>/` (at most 20 per pull
  request) besides the latest review, which stays where it is. Older saved reviews keep working: the latest file counts as
  part of the history.
- The quality report counts, over completed pull requests that were also reviewed at an earlier commit, the findings of the
  released rules in the earlier commits and how many are gone at the merge commit (same rule, same file, within three
  lines). Card "Fixed before merge" with the base ("gone in a later commit · 14 of 19 · 6 PRs"), column "Fixed before
  merge" in the table by rule, both in the Markdown export.
- Decision 89, roadmap 11m.

Not part of it: the state of the comment threads in the quality report (it stays in rule effectiveness), YADE Web (it has no
reporting yet, change add-web-reporting).

## Capabilities

### New Capabilities
None.

### Modified Capabilities
- `manager-reporting`: new requirement "Fixed before merge" in the quality report.

## Impact
`ReviewStore` (Yade.Core), `ReviewWorkflow.History`, `ReportingService.CountFixed` and `Quality`, the quality report page
(board "Reporting · quality report" of the design canvas, card and table column only), manual chapters 10 and 15,
`docs/architecture.md`.
