# Proposal: add-todo-report-tiles

## Why
The design of To do (board "To do") shows how quality moves ("Crit + major · 8 weeks ▼ 8 pts · Open reporting →") and what the
reviews of the day cost. To do has neither, so the start page says nothing about the effect of YADE. Gap A8 of the reconciliation
of plan and software (owner, 20.12.2026).

## What Changes
- To do gets two tiles below the blocks Review and Train:
  - "Critical or major · last 8 weeks": share of the pull requests reviewed in the last 8 weeks with a critical or major finding
    of a released rule, change in points against the 8 weeks before, number of pull requests; "Open reporting →" opens the
    quality report.
  - "Reviews today": cost of today's reviews in USD and their model calls.
- Both come from the saved reviews on this computer, no call to Azure DevOps; not shown when the reviews cannot be read or the
  area Review is hidden.
- Roadmap 11t; no new decision (the budget per run of decision 54 stays as it is; the tile shows no daily budget, because there
  is none).

## Capabilities

### New Capabilities
- `manager-review`: numbers on To do.

### Modified Capabilities
None.

## Impact
`ReportingService.Pulse`, `ReviewPulse`, `ReviewSession.Pulse`, `IReviewNavigator.OpenQualityReport`, To do (board "To do": two
cards in the card style of the reports), manual chapter 8.
