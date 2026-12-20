# Proposal: fix-costs-count-every-call

## Why
Owner test 20.12.2026: the rules of a project are all `observe`, many review runs and gym runs were made, yet the cost
overview shows (close to) 0, the review run says `? USD`, and the overview has no monthly chart of execution and
training as the design board "Reporting · Costs" shows. Owner: every model call costs money, whatever the status of
the rule; the costs cannot be 0.

Causes found in the code:
- The cost of a call is fixed when it runs (`ModelGateway`: `model.Price?.Cost(...)`). A model without a price in
  `models.json` at that moment gets `CostUsd = null` for good, although the tokens are known.
- `CostReport.Build` adds `CostUsd ?? 0`; the overview shows the zero as an amount and the calls without price only
  in a column at the end. `ReviewOverview.Usd` shows `?` for the whole run when one rule has no price; the quality
  report tile adds `?? 0` again.
- `ReviewService.Save` writes no usage record for single-rule runs (rule development and improvement), when
  `stats.enabled` is false or when the rule folder has no remote – those calls never reach the cost overview.
- The cost page has tables only (years, months, rules); no chart.
- A usage record does not keep the status of the rule at the time of the run, so the cost of observe rules cannot be
  shown apart.

## What Changes
- **Price at report time**: a call without a stored cost is priced from its stored tokens with the current price list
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
