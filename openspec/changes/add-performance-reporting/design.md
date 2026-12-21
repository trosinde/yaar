# Design: add-performance-reporting

## Data
- `RuleRun` and `UsageEntry` get `Seconds` (wall time of the rule's model calls, retries included); `ReviewResult` and
  `UsageRecord` get `Seconds` (whole run, fetching included). `QueueSeconds` of YAAR Web waits for `add-web-workers`. Optional fields: records written before this change have none and every
  report says "no time recorded" for them instead of 0.
- No new kind of data: still ids, commits, counts, tokens, cost and now times – no code, no text, no names.

## Numbers
- The records are those of the cost page (`CostService.Records`: branch `yaar-stats` plus this computer's outbox, same
  five-minute cache); reviews and reviews with statistics switched off count, rule tests do not. Reading costs nothing.
- Per period (day, 7, 30 and 365 days back from now): reviews, reviewed pull requests, mean and longest seconds of the
  reviews with a time, cost of the priced calls.
- Per rule over the last year, only runs where the model was asked: runs, mean and longest seconds, share of the time of
  all rules, cost per run (priced calls only), findings, date of the last finding, runs since the last finding.
- Removal candidate: at least 50 runs since the last finding (or without any). Expensive: the top tenth (at least one)
  by cost per run or by mean time, only when more than one rule ran. Constants in `PerformanceReport` for now.

## Views
- Project: drawn first on the Fat Client and Web design canvases (section 7 "Planned screens"), then built in both
  clients from the same service.
- Server: YAAR Web only (the manager has no server). Sorted by total run time, link to the project's view.

## Decided when built
- The manager shows the records of everyone, pipeline included, like the cost page.
- Share marked wrong and completed pull requests stay in their reports; the page points there.
- No new design boards: the pages follow the layout of Reporting › Costs (cards, tables, bars) and are listed in the UI
  guideline.
