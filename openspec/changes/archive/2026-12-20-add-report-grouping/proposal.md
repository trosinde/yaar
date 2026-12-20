# Proposal: add-report-grouping

## Why
The concept groups reports "by path, team or reviewer group, never by person" (Fat Client section 1, boards "Reporting · quality
report" and "Reporting · review coverage" with "Group by"). Today the reports group by path only. Gap A5 of the reconciliation of
plan and software (owner, 20.12.2026).

## What Changes
- `yaar.json` gets `reporting.teams`: a list of teams, each a name and code paths. Settings › Projects edits it as text, one
  team per line `name: path, path`; a wrong line is not saved and says what is wrong.
- Quality report: "Group by" path or team (shown only with teams); "Findings by team" with findings and pull requests per team,
  files of no team as "no team"; Markdown export with a section "By team".
- Review coverage: column "Team" in the table of pull requests merged without a review of the group.
- Decision 92, roadmap 11p.

## Capabilities

### New Capabilities
None.

### Modified Capabilities
- `manager-reporting`: new requirement "Group by team".

## Impact
`YaarConfig` (`ReportingSettings`, `ReportTeam`), `RuleConfigFile` (`Teams`, `ParseTeams`, `TeamsText`), `ReportingService`
(`ByTeam`, quality and coverage), Settings › Projects (one text box), quality report (combo box "Group by"), review coverage
(one column), manual chapters 5 and 10.
