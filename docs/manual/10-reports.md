# Reports

**Reporting** in the activity bar on the far left opens five read-only reports of the current project. Quality report, rule
effectiveness and review coverage read the saved reviews on this computer and the decisions of the team (only your own
when decisions are not shared, see [Review](08-review.md#working-on-the-same-pull-requests-as-a-team)); per finding the
newest decision counts; **Costs** and **Performance** read the whole
team's data from the rule repository. Each report has a period: pick the first and the last day in the calendars; the report reads again at once. **Apply**
reads again with the other filters.

## Quality report

Where does pull request quality stand against the rules in scope? **Rules** in the filter row chooses **released** (what
the pipeline gate would say) or **released and observe** (where the project stands before rules are released). A
project without any released rule starts with released and observe and says so; observe findings are never posted.
Choosing **released** there shows no number at all, never a misleading 0 %.

![The quality report: 18 % of the pull requests with critical or major, 0.4 findings per reviewed pull request, cost of the report, pull requests per month by worst finding, findings by level, hotspots by path](images/quality-report.png)

Completed pull requests count by their close date, open ones by creation ("with open pull requests"). **Mine** keeps only
your own pull requests – those of the person signed in to Azure DevOps – so authors can look at their own work; the
report never names other people. The plan above
the cards says how many pull requests the period has and how many are reviewed – the same number as in the cards: a pull
request counts once its saved review at the current commit ran every rule in scope. Reviews of a review run are reused,
so they are never paid twice. Pull requests reviewed only at an older commit are named and left out. **Review n new PRs ·
≈ …** asks once and reviews the pull requests not covered yet – completed ones with the rules in scope, open ones with
observe and released, so their observe findings still reach "Go through findings"; rules that already have a result for the
commit do not run again. A stopped run continues next time.
Nothing is posted.

The report shows:

- the share of pull requests with critical or major findings, findings per reviewed pull request, **fixed before merge**
  and the cost,
- pull requests per month by their worst finding (red critical, yellow major, grey minor, green clean),
- with observe in scope: how many findings come from observe rules, and "observe" next to such rules and pull requests;
  an empty section says why (no finding of the rules in scope, or no rule in scope),
- findings by level – L1 and L2 can be left to YAAR; L3 and L4 show where architects are still needed,
- hotspots by folder – or, with teams in the project settings, **Group by** team: findings and pull requests per team
  (files of no team as "no team") –, a table by rule with the share of findings you confirmed, and the most notable
  pull requests.

**Fixed before merge** looks at the completed pull requests that YAAR also reviewed at an earlier commit – for example
by the automation while the pull request was open. Of the findings of the released rules in those earlier commits, it
counts how many were gone at the merge: no finding of the same rule in the same file within three lines. A finding seen
in several commits counts once. The card says on how many pull requests the number rests; the table by rule has the
same column. A pull request reviewed only once does not count, so the number needs reviews while pull requests are open.
YAAR keeps one review per commit and pull request, at most 20.

**Compare periods** also reads the period of the same length directly before – from the saved reviews only, nothing is
reviewed for it. The cards then say how the share with critical or major changed ("▼ 9 pts against 2026-09-01 –
2026-11-30") and the findings per pull request before; the table by rule gets the column **Trend**: the share of
applicable pull requests with a finding before and now ("▼ 31 → 12 %", "new" when the rule had none before). Below the
monthly chart, **Rule changes in the period** lists the commits of the rule repository that changed a rule, so a drop
can be read next to the change that caused it.

**Export Markdown and HTML** writes the report as a Markdown file and as an HTML page next to it and opens the Markdown
file – for a mail or a wiki page; open the HTML page in the browser and print it to get a PDF; with a comparison it
is part of the file.

## Rule effectiveness

Which rules earn their tokens on real pull requests?

![Rule effectiveness: per rule in review the reviews, how often it was applicable, findings and your decisions, further columns by scrolling; on the right the checklist from observe to released with Release as released and Back to gym](images/effectiveness.png)

Per rule in review: reviews, how often it was applicable (a changed file matched the files it applies to), findings,
your decisions (posted / wrong / skipped) with the **precision** posted ÷ (posted + wrong), and the cost. **Read comment
threads** adds the state of the posted comments in Azure DevOps (fixed, won't fix, active); threads that are still
active or "won't fix" appear in the checklist of an observe rule as a hint to read them before you decide. **Collect
statistics now** moves the usage records of this computer into the rule repository's branch `yaar-stats` (as
`yaar stats collect`); the line below the filters says how many are not collected yet.

| Mark | When |
|---|---|
| ready for released | observe, applicable on enough pull requests, precision high enough |
| noisy · back to gym | precision too low, at least 3 decisions |
| works | released, precision high enough |
| never applicable / no finding | after enough reviews |

"Ready for released" also stands on To do, Rules, Gym and the rule itself. There all saved reviews count, as in the question before a
release; the report counts the period you chose, so its numbers can be lower.

The panel on the right shows the checklist of the selected observe rule with **Release as released** and **Back to
gym**. It is a hint, not a gate: releasing a rule that is not ready asks first. The thresholds are your team's, in
`yaar.json` of the rule repository, so everybody decides with the same numbers:

```json
"release": {
  "minPullRequests": 10,
  "minPrecision": 0.8,
  "noisyPrecision": 0.7,
  "rules": { "DEMO-003": { "minPullRequests": 5 } }
}
```

## Review coverage

How many completed pull requests had a human review – and what did YAAR find where nobody looked?

![Review coverage: 7 completed pull requests, 57 % with a review of the group Demo Architects, pull requests per month with and without a review of the group, and the pull requests merged without such a review where YAAR found critical or major](images/coverage.png)

**Reviewer group** is a group of Azure DevOps, picked from the groups that voted in the period (or typed, for example
`[Demo]\Architecture`); it is kept per project. Without a group the card says **With a human review**. A pull request counts as reviewed when the group voted, or someone voted for it; without a group, any vote but
the author's counts. **Mine** keeps only your own pull requests. Per month: with a review of the group, or YAAR only. The
table lists pull requests merged without such a review where YAAR found critical or major, with their folder and, with
teams in the project settings, their team. Persons are not ranked.

## Costs

What do rule execution and training cost, per month and per year, and what is to be expected – for everyone who works
with the rule repository, not only this computer.

The page reads the usage statistics of the branch `yaar-stats` and the gym results under `evaluation/results/` of the
rule branch. It fetches them when it opens, at most every five minutes; **Refresh** fetches at once. The line under the
title says when the data was read and how many notes of this computer are not pushed yet (they count all the same).
When the rule repository cannot be reached, the page shows the last data with a warning instead of only your own. A
rule folder without a remote `origin` has nothing to share: the page then shows the costs of this computer only and
says so.

Every model call counts – whatever the status of the rule (draft, observe, released), whether it ran in a review over
several rules, alone for a rule test or improvement, or in the gym, and also when the usage statistics are switched off
in `yaar.json`.

Reading the rule repository runs as a job: the jobs list shows the step and **Stop**, and you can use other pages
meanwhile. For five minutes the page then opens at once; **Refresh** reads again.

- **Cards**: cost of the running year so far – execution split into released and observe/draft rules –, its expected
  total, the projection of the next year, and the execution cost per reviewed pull request of the last full month.
- **Grouping** among the rules of a month is no rule: it is the call per pull request that puts findings with one cause together
  ([chapter 8](08-review.md#findings-with-one-cause)). It counts as execution of released rules.
- **Cost per month**: one bar per month of the selected year, execution and training stacked; the running month (`*`)
  shows its expected total as an outline, the next month its forecast. A month with calls without price is marked. Click
  a bar to select the month in the tables.
- **Years**: past years with their actual cost; the running year as actual → expected; the next year as projection.
  Execution and training stay apart, each with the total.
- **Months** of the selected year: execution, training, total, reviewed pull requests, cost per pull request, rules
  created and released, calls without price. The running month shows actual → expected at the month's end.
- **Rules** of the selected month, with the cost per model.
- **Rule development and training budget**: rules created and released, training cost per created and per released
  rule. Enter the number of new rules planned for next year and **Use in projection**; empty takes the history.

How it projects: execution takes the mean of the last three full months; training takes the new rules per month of the
last three full months × the training cost per created rule. The running month is extrapolated from its days so far.
Below 14 days of data there is no projection. All amounts are estimates from tokens and the price list
(`models.json`); a call that ran before its model had a price is priced from its tokens with today's list. Calls
without a price are never added as 0: the amount reads like `12.40 USD + 37 calls without price`, and the note names
the models – GitHub Copilot calls are billed by your plan, other models get a price in **Settings › Models › Update
pricing**. The same text stands wherever a cost is shown: the header of a review run, the quality report and To do. Not included: grouping review comments
into rule candidates in OpenCode (Train › New rules) runs outside YAAR; only measuring the drafts in the gym is counted.

**Export Markdown and CSV** writes both files into the folder `reports` next to `projects.json` and opens the Markdown
file.

## Performance

How many reviews ran, how long they took, and which rules are slow, expensive or never find anything – for everyone who
works with the rule repository. The page reads the same usage statistics as **Costs**, at the same time and with the
same **Refresh**; reading it costs nothing.

- **Cards**: reviews this week, mean time of a review in the last 30 days, removal candidates and expensive rules.
- **Reviews**: per day, week (7 days), month (30 days) and year (365 days) the reviews, the pull requests reviewed, the
  mean and the longest time of a review, and the cost.
- **Rules, slowest first**: every rule that a model checked in the last year with its mean time (with a bar), longest
  time, share of the time of all rules, runs, cost per run, findings and the day of its last finding.

Marks are hints; nothing changes by itself:

- **removal candidate** – no finding in the last 50 runs. Look at the rule: maybe it checks something that no longer
  happens, or it overlaps with another one.
- **expensive** – among the costliest or slowest tenth of the rules. A cheaper model or a narrower `applies_to` may help.

Reviews recorded before YAAR measured times count for reviews and cost and show "no time
recorded" instead of a time; they are left out of mean and longest time. How often a finding was marked wrong is under
**Rule effectiveness**, completed pull requests under **Review coverage**.
