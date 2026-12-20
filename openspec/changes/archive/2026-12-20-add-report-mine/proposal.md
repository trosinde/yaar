# Proposal: add-report-mine

## Why
The concept lets authors see their own pull requests in the reports ("Mine", Fat Client section 1, board "Reporting · review
coverage") without ranking people. The reports have no such filter. Gap A6 of the reconciliation of plan and software (owner,
20.12.2026).

## What Changes
- Check box "Mine" on the quality report and the review coverage: only the pull requests of the person signed in to Azure
  DevOps; a line "Only pull requests of <name>" above the cards.
- The estimate of "Review n new PRs" covers only the own new pull requests.
- `yade report quality|coverage --mine` on the command line.
- Decision 93, roadmap 11q.

## Capabilities

### New Capabilities
None.

### Modified Capabilities
- `manager-reporting`: new requirement "Mine".

## Impact
`ReportingService.Me`, `ReportingService.Mine`, `Coverage(…, author)`, `ReportCommand`, the pages quality report and review
coverage (boards "Reporting · quality report" and "Reporting · review coverage": one check box, one line), manual chapters 10,
13 and 15.
