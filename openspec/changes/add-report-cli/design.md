# Design: add-report-cli

## D1 Only input and output in the command line
`ReportCommand` reads the options, builds a `Project` and a `YadeEnvironment` (with `--reviews`, `--cache` and `--models-file`
as the variables `YADE_REVIEWS`, `YADE_CACHE`, `YADE_MODELS`) and calls `ReportingService` or `CostService`. Markdown comes
from the report records (`ToMarkdown`), JSON is the record serialized with camelCase names and enums as strings.

## D2 Money only with --yes
`quality` never reviews on its own. Without `--review-new` it reports the saved reviews and names the pull requests left out
with the estimate; with `--review-new` and without `--yes` it shows the estimate and exits 1; with both it reviews like
"Review n new PRs" in the manager (4 model calls at a time) and reports.

## D3 Period
`--from` and `--to` as `yyyy-MM-dd`, both days included; without them the last 90 days. `effectiveness` uses only `--from`.
