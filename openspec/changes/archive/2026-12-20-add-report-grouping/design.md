# Design: add-report-grouping

## D1 Teams are paths, not Azure DevOps teams
Azure DevOps teams own area paths and boards, not code folders; the reports are about code. A team is therefore a name and a
list of code paths in the rule repository's `yaar.json`, so the whole team uses the same grouping. A file belongs to the team
with the longest matching path (case-insensitive, `\` and `/` alike).

## D2 Editing
One text box in Settings › Projects, one team per line `name: path, path` (decision 62: every key of `yaar.json` in the settings).
Paths are normalized to `src/Weighing/`. An empty box removes `reporting.teams`.

## D3 UI
Combo box "Group by" (path, team) above the hotspot list, only when teams exist; one `DataGridTextColumn` "Team" in review
coverage. Existing styles of the guideline only.
