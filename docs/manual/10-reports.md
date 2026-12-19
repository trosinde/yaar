# Reports

**Reporting** at the top left switches to three read-only reports of the current project. They read the saved reviews
and your decisions on this computer. Each report has a period: pick the first and the last day in the calendars; the report reads again at once. **Apply**
reads again with the other filters.

## Quality report

Where does pull request quality stand against the **released** rules?

![The quality report: 18 % of the pull requests with critical or major, 0.4 findings per reviewed pull request, cost of the report, pull requests per month by worst finding, findings by level, hotspots by path](images/quality-report.png)

Completed pull requests count by their close date, open ones by creation ("with open pull requests"). The plan above
the cards says how many pull requests the period has and how many are reviewed. **Review n new PRs · ≈ …** asks once
and reviews those without a saved review at their current commit – completed ones with the released rules, open ones
with observe and released, so their observe findings still reach "Go through findings". Unchanged pull requests are
skipped, so a stopped run continues next time. Nothing is posted.

The report shows:

- the share of pull requests with critical or major findings, findings per reviewed pull request and the cost,
- pull requests per month by their worst finding (red critical, yellow major, grey minor, green clean),
- findings by level – L1 and L2 can be left to YADE; L3 and L4 show where architects are still needed,
- hotspots by folder, a table by rule with the share of findings you confirmed, and the most notable pull requests.

**Export Markdown** writes the report as a Markdown file and opens it – for a mail or a wiki page. "Fixed before merge"
is not measured yet.

## Rule effectiveness

Which rules earn their tokens on real pull requests?

![Rule effectiveness: per rule in review the reviews, how often it was applicable, findings, your decisions, precision and cost; on the right the checklist from observe to released with Release as released and Back to gym](images/effectiveness.png)

Per rule in review: reviews, how often it was applicable (a changed file matched the files it applies to), findings,
your decisions (posted / wrong / skipped) with the **precision** posted ÷ (posted + wrong), and the cost. **Read comment
threads** adds the state of the posted comments in Azure DevOps (fixed, won't fix, active).

| Mark | When |
|---|---|
| ready for released | observe, applicable on enough pull requests, precision high enough |
| noisy · back to gym | precision too low, at least 3 decisions |
| works | released, precision high enough |
| never applicable / no finding | after enough reviews |

The panel on the right shows the checklist of the selected observe rule with **Release as released** and **Back to
gym**. It is a hint, not a gate: releasing a rule that is not ready asks first. The thresholds are your team's, in
`yade.json` of the rule repository, so everybody decides with the same numbers:

```json
"release": {
  "minPullRequests": 10,
  "minPrecision": 0.8,
  "noisyPrecision": 0.7,
  "rules": { "DEMO-003": { "minPullRequests": 5 } }
}
```

## Review coverage

How many completed pull requests had a human review – and what did YADE find where nobody looked?

![Review coverage: 7 completed pull requests, 71 % with a review of the group Demo Architects, pull requests per month with and without a review of the group, and the pull requests merged without such a review where YADE found critical or major](images/coverage.png)

**Reviewer group** is a group of Azure DevOps, picked from the groups that voted in the period (or typed, for example
`[Demo]\Architecture`); it is kept per project. Without a group the card says **With a human review**. A pull request counts as reviewed when the group voted, or someone voted for it; without a group, any vote but
the author's counts. Per month: with a review of the group, or YADE only. The table lists pull requests merged without
such a review where YADE found critical or major, with their folder. Persons are not ranked.
