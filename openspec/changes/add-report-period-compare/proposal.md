# Proposal: add-report-period-compare

## Why
The quality report shows one period. The design (board "Reporting · quality report") and the gap list (priority 3) want to see
whether quality moves: change against the period before, trend per rule and the rule changes that explain it. Gap A4 of the
reconciliation of plan and software (owner, 20.12.2026).

## What Changes
- Check box "Compare periods" on the quality report: the period of the same length directly before is read from the saved
  reviews only (no review, no cost).
- Card "PRs with critical or major" says "▼ 9 pts against <period>", card "Findings per reviewed PR" the value before.
- Column "Trend" in the table by rule: share of applicable pull requests with a finding, before → now ("▼ 31 → 12 %", "new").
- "Rule changes in the period": commits of the rule repository that changed a rule file, below the monthly chart.
- Markdown export with a section "Compared with …". Decision 91, roadmap 11o.

Not part of it: the command line (`yade report quality` gets `--compare` once add-report-cli is merged), YADE Web.

## Capabilities

### New Capabilities
None.

### Modified Capabilities
- `manager-reporting`: new requirement "Compare periods".

## Impact
`ReportingService` (`Before`, `Compare`, `Trends`, `RuleChanges`, `ParseRuleChanges`), `QualityComparison`, `RuleTrend`,
`QualityRuleRow.Trend`, quality report page (board "Reporting · quality report": check box, card notes, one column, one list),
manual chapter 10.
