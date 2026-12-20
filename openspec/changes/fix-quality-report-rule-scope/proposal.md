# Proposal: fix-quality-report-rule-scope

## Why
Owner test 20.12.2026: a project whose rules are all `observe` has hundreds of findings in the last review run (open
pull requests × rules), but the quality report shows `0 %`, `0.0` findings per pull request, empty "By rule", "Hotspots"
and "Most notable pull requests" – and bars that look like "major". The report contradicts the rest of the manager.

Causes found in the code:
- `ReportingService.Quality` keeps only findings of `released` rules, and `RunQuality` reviews completed pull requests
  with `released` rules only. With no released rule a completed pull request is reviewed with an empty rule set and
  then counted as "reviewed" and "clean". A wrong zero is worse than no number.
- The saved reviews of the review run (observe and released over the open pull requests) are not used for the report
  when they do not cover released-only completed pull requests; the observe findings are filtered away.
- "Reviewed" in the header (`375 PRs · 52 reviewed · 323 new`, reviewed at the current commit) and in the tile
  (`0 of 53 reviewed`, a saved review at any commit) count differently.
- The bars per month are `CleanBrush` (#C6F36B), the same colour as the accent and the yellow buttons, so "clean"
  reads as "major" (`MajorBrush` is orange). The owner wants real red, yellow, green.
- Empty sections say nothing about why they are empty.

## What Changes
- **Rule scope** of the report: "Rules: released" or "Rules: released and observe". Default `released`; when the project
  has no released rule, the default is `released and observe` and the report says
  `No released rule yet – showing observe rules. Observe findings are not posted.`
- With observe in scope, observe findings count in every number, chart and table; they are marked `observe` in "By
  rule" and "Most notable pull requests", and a tile line names how many of the findings come from observe rules.
- **Reviewed means covered**: a pull request counts as reviewed only when its saved review at the current commit ran
  every enabled rule of the scope (or the rule did not apply). Saved reviews of the review run are reused and never paid
  twice; a pull request that is not covered is reviewed with the rules of the scope after the usual question with
  estimate. Its saved review is replaced whole rather than merged, so finding numbers and triage decisions stay
  consistent (in practice the missing rules are nearly all of them: completed pull requests ran with released only).
- **No rule, no review**: when the scope holds no enabled rule, nothing is reviewed and no number is shown; the report
  says `No released rule in this project. Choose "released and observe" or release a rule.`
- Header and tiles use the same count (covered at the current commit); pull requests reviewed only at an older commit
  are named as `n reviewed at an older commit`.
- **Colours**: worst finding critical red, major yellow, minor grey, clean green – green distinct from the accent.
  Tokens `CleanBrush` and `MajorBrush` change in guideline and `tokens.json` together (decision 65).
- **Empty sections say why**: `No finding of the rules in scope in this period` or `No rule in scope`.
- The command line (`yade report quality`) gets `--with-observe` with the same meaning.

## Capabilities

### New Capabilities
None.

### Modified Capabilities
- `manager-reporting`: requirement "Quality report" changes; new requirement "Quality report rule scope".

## Impact
`ReportingService.PlanQuality`, `RunQuality`, `Quality`, `QualityReport` (scope, observe count, older-commit count),
`ReportCommand`, `ReportingPages` (quality report view model), `QualityReportView.xaml` (board "Reporting · Quality
report": scope choice in the filter row, notices, observe marks), `docs/design/tokens.json` and
`docs/design/ui-guideline.md` (CleanBrush, MajorBrush), manual chapter 10 (Reporting). New owner decision for the
scope and the colours; roadmap row with this change.
