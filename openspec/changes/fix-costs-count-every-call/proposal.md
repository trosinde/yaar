# Proposal: fix-costs-count-every-call

## Why
Owner test 20.12.2026: the cost page has the data (prices are set, 164.73 USD for December), but it does not follow the
design board "Reporting · Costs": no monthly chart of execution and training, and the tables push their numbers to the
far right. Elsewhere costs disappear: the review run says `? USD`, and the quality report shows a cost of 0 although
many observe rules ran. Owner: every model call costs money, whatever the status of the rule; an unknown cost is
never 0.

Causes found in the code:
- One call without a price (a GitHub Copilot model) makes the cost of a whole review `null` (`Reviewer`: `cost is null
  || answer.CostUsd is null ? null : …`); `ReviewOverview.Usd` then shows `?` for the whole run instead of the priced
  part.
- The quality report adds `CostUsd ?? 0` and counts only released rules; the To do tile adds `?? 0` too.
- `ReviewService.Save` writes no usage record for single-rule runs (rule development and improvement), when
  `stats.enabled` is false or when the rule folder has no remote – those calls never reach the cost overview.
- The cost of a call is fixed when it runs; a call made before its model had a price stays unpriced for good, although
  its tokens are known.
- The cost page has tables only, with the first column taking all the width.
- A usage record does not keep the status of the rule at run time, so observe cannot be shown apart.

## What Changes
- **Price at report time** (safety net): a call without a stored cost is priced from its stored tokens with the current price list
  when the overview is built; "Update pricing" therefore fixes past months too. Calls whose answer had no usage are
  counted as `calls without usage`.
- **Unknown is never 0**: every amount with unpriced calls shows the priced part and the rest, e.g.
  `12.40 USD + 37 calls without price` with the models named and a link "Settings › Models › Update pricing". The same
  in the review run header, the quality report tile and the To do tile. GitHub Copilot calls stay counted, not priced
  (billed by the plan), and are named as such.
- **Every call is recorded for cost**: single-rule runs write a record of kind `rule-test` (cost only, ignored by the
  usage statistics, decision 37 stays); with `stats.enabled` false a record holds model, tokens and cost but no
  outcome per rule; without a remote the calls stay in the local outbox and the overview counts them as
  `of this computer only`.
- **Status at run time**: each usage entry keeps the rule status (`draft`, `observe`, `released`); older records take
  the current status. The rules of a month show the status, and the cards split execution into released and observe.
- **Tables readable**: the first column no longer takes all the width; amounts stand next to their labels.
- **Monthly chart** above the tables (board "Reporting · Costs"): one stacked bar per month, execution and training
  in two token colours, the running month marked `*` with its projection drawn as an outline, the next month as
  forecast; clicking a bar selects the month in the tables.
- The command line (`yade report costs`) prints the same amounts with the same rest text.

## Capabilities

### New Capabilities
None.

### Modified Capabilities
- `manager-reporting`: requirement "Cost overview for training and rule execution" changes; new requirement
  "Monthly cost chart".
- `rule-usage-stats`: requirement "Recording is optional and never breaks a review" changes.

## Impact
`ModelGateway` (unchanged tokens), `UsageRecord`/`UsageEntry` (kind, status; old files stay readable), `ReviewService.Save`,
`StatsService` (ignores `rule-test` records), `CostReport.Build` and `CostService` (price at report time, unpriced
calls, status split), `ReviewOverview` and `ReportingService` (no `?`, no hidden zero), `ReportCommand`,
`CostsPageViewModel` and `CostsPageView.xaml` (chart, board "Reporting · Costs"), manual chapter 10. New owner decision
(every call counts, unknown is never 0); roadmap row with this change.
