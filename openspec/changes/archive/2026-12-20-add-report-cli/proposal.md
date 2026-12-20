# Proposal: add-report-cli

## Why
The reports of the manager's Reporting area exist only in the manager. Roadmap 9 asks for the quality report over a period as
JSON or Markdown from the command line, and YAAR Web and pipelines need the same numbers without the manager. Gap A7 of the
reconciliation of plan and software (owner, 20.12.2026).

## What Changes
- New command `yaar report quality|effectiveness|coverage|costs <root> --repo <url>` (and `--project <name>`), period
  `--from`/`--to` (default the last 90 days), `--format md|json` (costs: `md|csv`), `--out <file>`.
- `quality` reads the saved reviews and says how many pull requests it left out; `--review-new` reviews them first and asks
  for `--yes` before it spends money (decision 39); `--open-prs` takes open pull requests of the period.
- `effectiveness [--threads]`, `coverage [--group <reviewer group>]`, `costs [--planned-rules <n>] [--refresh]`.
- Markdown of rule effectiveness and review coverage in the application layer, next to the existing ones of the quality report
  and the costs.
- Decision 90, roadmap 9 done and 11n.

## Capabilities

### New Capabilities
- `report-cli`: the reports on the command line.

### Modified Capabilities
None.

## Impact
`Yaar.Cli` (`ReportCommand`, dispatch, usage, `--project` expansion), `EffectivenessReport.ToMarkdown`,
`CoverageReport.ToMarkdown`, manual chapters 13 and 15. No screen changes.
