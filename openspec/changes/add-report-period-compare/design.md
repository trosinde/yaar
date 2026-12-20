# Design: add-report-period-compare

## D1 Period before
Same number of days, ending the day before the period starts. Read with `PlanQuality` and `Quality` like the report itself, but
never `RunQuality`: a comparison costs nothing. Pull requests of the period before without a saved review are left out; when
none is reviewed the card says "no reviewed PR in <period>".

## D2 Trend
Per rule of the current report: pull requests with a finding ÷ applicable pull requests, before and now, rounded to whole
percent. No value before → "new"; no value now → "–".

## D3 Rule changes
`git log --no-merges --format=@%cs%x09%s --name-only --since --until -- rules` in the rule folder; every listed file that is a
rule (by its relative path) gives one change per commit. Shown as a list under the monthly chart (a marker inside the bar chart
would need a chart control the manager does not have). No git work tree → no list.

## D4 UI
A `CheckBox`, a line of subtle text, one more `DataGridTextColumn`, one `ItemsControl` with `Subtle` text: only existing styles
of the guideline.
