# Design: add-report-mine

## D1 Who is "me"
`ReviewWorkflow.Me()` as for shared decisions: the display name from Azure DevOps `connectionData`, else the Windows user. A
pull request is mine when its author's display name is the same (case ignored).

## D2 Filter, not ranking
"Mine" removes the other pull requests before the report is computed; nothing shows numbers per other person. The plan's model
calls and USD are scaled to the own new pull requests.

## D3 UI
One `CheckBox` "Mine" in the filter row and one `Subtle` line on each of the two pages, existing styles only.
