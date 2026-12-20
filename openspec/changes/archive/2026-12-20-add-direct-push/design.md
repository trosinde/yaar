# Design: add-direct-push

## Context
Review usage: `ReviewService.Save` writes one record per review into the outbox; `StatsBranch.Collect` pushes records to
branch `yaar-stats` from a clone of its own, retries a rejected push three times and never stores a record twice
(change add-rule-usage-stats, D3). Gym: `GymReport.WriteResult` writes `evaluation/results/<rule-id>/<time>.json` into
the rule folder; `GymRelease` commits locally. The rule branch is protected: changes only through pull requests.

## Decisions

### D1 Review usage: collect at the end of each review run
`ReviewWorkflow.CollectUsage()` runs `StatsService.Collect(projectRules, null)`; the manager's review run job and the
automatic run call it once at their end (by hand, scheduled, batch), as the last step of the same job. A failure is a warning in the log and on the run, never a failed
run; the records stay in the outbox. The daily collection of the automation stays as the catch-up. Single-rule runs
write no record (unchanged), so they push nothing.
Alternatives: push per pull request (one commit per review, many pushes in a batch of 50 pull requests); push only
daily (today, data arrives late). Rejected.

### D2 Gym results: own clone, own branch, pull request
`RulePublisher.Publish(ruleRepoUrl, ruleBranch, files, title)`:
1. Clone of its own below the statistics folder (`stats/repos/<key>`, the same clone as `StatsBranch`, other branch);
   fetch the rule branch.
2. New branch `yaar-gym/<yyyyMMdd-HHmmss>-<short id>` from `origin/<rule branch>`; copy the files (same relative
   paths); one commit "yaar gym: <n> results" (or "yaar gym release <rule-id>"); push.
3. Create the pull request into the rule branch: title as the commit, description lists rules, models, gate 1 and
   cost; label `yaar`.
4. Set auto-complete by the user: squash merge, delete the source branch, no work item transition.
5. Wait up to 30 s for the state. Completed → done. Still active → read the policy evaluations and report the blocking
   ones by name ("Minimum number of reviewers", "Build"); keep the pull request with auto-complete on.
The user's rule folder is not touched: no commit, no push, unpushed rule edits stay local. The local result file stays
where the gym wrote it; when "Sync rules" later fast-forwards to a rule branch that contains the same file with the
same content, it is not a local change (D5).
Never bypass policies, even when the user has the right to.
Alternatives: commit and push in the user's rule folder (would push unpushed rule edits too, and the rule branch
refuses direct pushes); results on `yaar-stats` (owner: they belong with the rule under `evaluation/`). Rejected.

### D3 One pull request per measurement run
A batch measurement of many rules creates one pull request with all its result files, not one per rule.
`gym release` creates its own pull request with the rule file and its newest result.

### D4 Open pull requests of YAAR
The manager keeps the ids of the pull requests it created (`stats/pull-requests.json`) and shows the active ones on the
gym page with the blocking policy and a link. A completed or abandoned pull request disappears from the list.

### D5 Sync rules and the local result file
Before the fast-forward, "Sync rules" removes untracked files under `evaluation/results/` whose path and content are in
the incoming commits. Other untracked or changed files still stop the sync, as today.

### D6 Team report
Owner: the data is always evaluated as a whole, never only what one computer has.
Data: branch `yaar-stats` (all review records) and `evaluation/results/**.json` of `origin/<rule branch>`, both read
from the clone of D2, never from the working copy.
Pull: implicit and explicit. Opening the report (and `yaar stats show`) fetches both branches first, at most once per
5 minutes; the button "Refresh" fetches at once. The title shows the time of the data ("Data of 19.12.2026 14:05").
When the fetch fails, the report shows the last fetched state with the warning "Rule repository not reachable, data of
<time>"; it never silently shows only local data. Per rule and month: review runs, applicable,
findings, execution cost (records), training cost (all runs of all result files of that rule), total. A filter for
period and category. Records not collected yet on this computer are added and the title says how many.
`yaar stats show` gets the column `training USD` from the same source.

### D7 Cost overview
Owner: questions about cost will come, so the report starts with them. Overview first: execution, training, sum over
the period; then per month, per rule, per model. Costs are estimates from tokens and the local price list (decision 8,
no admin key); the date of the prices and the calls without a price (Copilot models, decision 61) are shown, never
hidden. Export as Markdown and CSV for slides and mails.

### D8 Expected monthly cost of rule execution
Owner: the monthly cost of reviews is the question that will come. Per month: actual execution cost, reviewed pull
requests, cost per reviewed pull request. Running month: cost so far ÷ days passed × days of the month. Next month:
mean of the last three full months (fewer when fewer exist). Shown as forecast; below 14 days of records no forecast.
Deliberately simple and explainable; no trend model. A new rule released in the month raises the cost; the overview
lists rules released in the last 30 days next to the forecast so the jump can be explained.

### D9 Year view and budget
Owner: costs per year for the budget. Cascade year → month → rule → model, each with execution, training and total.
Owner: the running year and a projection for the next year, not only the next year. Every year with data is listed, back to the first record; past years show actual cost only. Running year: actual so far +
projection of the remaining months = expected total. Next year: projection of twelve months. Execution projects the
mean of the last three full months; training projects new rules × mean cost per rule (D10). Training is uneven (bursts when rules are developed); it is forecast the same way but shown apart, so a
training burst does not hide in the review cost. Export (D7) contains the year view.

### D10 Development cost per rule and expected year total
Owner: an average for rule development from history. Created = first commit that adds the rule file on the rule
branch (from `git log --diff-filter=A` in the clone of D2); released = first commit with `status: released`. Training
cost of a rule = sum of all runs in all its result files. Means per created and per released rule, per month, year and
overall. Training forecast = new rules per month × mean cost per created rule; the number of new rules comes from the
last three full months or from a planned number the owner enters for the budget year (kept in the user's settings).
This replaces the plain three-month mean of D9 for training. Every year ends in one line "expected total": execution
plus training.

## Risks
- [Policy needs a reviewer] Pull requests of YAAR stay open → the manager shows them with the reason; the owner asks
  the Azure DevOps administrators for an exception (branch `yaar-gym/*` or path `evaluation/results/`).
- [No right to create branches or pull requests] → message with the missing right; results stay local and are
  published with the next measurement (all result files of the rule not yet on the rule branch).
- [Many small pull requests] One per measurement run; a batch counts as one run.
