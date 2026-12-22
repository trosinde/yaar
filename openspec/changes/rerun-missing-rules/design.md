# Design: rerun-missing-rules

## D1 Version of a rule
`RuleRun` gets `RuleVersion` = `GymResults.RuleFingerprint` of the rule file as it was loaded for the run. It ignores status, level, severity and the
examples: they do not change what the model is asked. Text, `applies_to` and every other edit do.

The model is compared too: when the rule now resolves to another model than the one in `RuleRun.Model`, the result does not count. Models are compared by name across
providers, so endpoint and GitHub Copilot are the same (decision 33). A new `PromptVersion` or YAAR version does not count: an update would review
everything again.

## D2 One question for all clients
`ReviewSchedule.Missing(saved, pullRequest, rules, model)` returns the rules to run:
- no saved review, or one of another commit: all selected rules;
- otherwise each selected rule without a run, with outcome `Error`, with another `RuleVersion` or with another model.

`NotApplicable` is a valid result. **Reviews saved before this change have no version: their results count as valid.** Otherwise the first run after the
update would pay for every open pull request again. Their failed and absent rules are run.

`IsCurrent` stays for the question it answers: may a finding be posted, is the pull request "changed since review".

## D3 Merge
`ReviewService.Save` merges into the saved review of the same commit:
- the rules that ran replace their runs, findings, errors and `Skipped` entries;
- the others stay. Level, severity and status of their findings come from the rule as it is now;
- results of rules that are gone, disabled or back in draft are removed, except of a rule this run named itself;
- findings are numbered again. Decisions match by commit, rule, file, line and occurrence, not by number, and keep fitting;
- when a rule fails now but has a valid result of the same version (`--all`, a time-out), that result stays; a failure never costs a result. When its
  result belongs to an older version, the old findings go and the rule is listed as failed;
- `CostUsd` is the sum over the runs. `Imported` is removed, because the review now holds own results and has to be shared again;
- `RuleRun.At` says when a rule ran here, so "Reviews today" does not count kept results of another day or another computer.

A single-rule run (`--rule`) is merged the same way. Until now it replaced the whole saved review.

Two computers that add rules to the same commit at the same time: the review saved last on the server counts (decision 125). What is lost there is
missing and runs again.

## D4 Failed rules in automatic runs
`RuleRun.Attempts` counts the failed calls at the same commit, version and model that used tokens. Scheduled, polled and web runs leave a rule out after 3 and
say "1 rule failed 3 times, left out". A run by hand always takes it. Failures without tokens (endpoint not reachable, budget used up) cost nothing
and do not count.

## D5 Who uses it
| Run | Rules |
|---|---|
| Manager "Run review", check box on (default) | missing |
| Manager "Run review", check box off | all selected |
| Scheduled and polled run, "skip unchanged" on / off | missing, D4 / all selected |
| `yaar review run` | missing; `--all` for all; `--rule` always runs |
| YAAR Web, schedule | missing, D4; the rules are fetched before the question |
| YAAR Web, started by an admin | missing |
| Quality report | plan as today (rules without any result); its run takes the missing rules |
| Pipeline check | all, as today |

The webhook keeps answering by commit: it reports pull requests, not rules. Missing rules follow with the schedule.

`yaar review run` prints the findings of the rules that ran with the numbers of the saved review, because `apply` uses these.

The check box reads "Only rules without a result for the current commit"; the stored setting keeps its name. The estimate counts the missing
rules per pull request. The line per pull request says `3 rules run, 38 kept · 0.120 USD`, or `unchanged, result kept` when nothing is missing.

## D6 Cost
The usage record, the budget of the automatic run and the line per pull request use the result of this run before the merge. Otherwise kept
results would be paid again in the reports.
