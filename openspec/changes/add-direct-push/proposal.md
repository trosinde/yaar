# Proposal: add-direct-push

## Why
Owner request (2026-12-19): whatever the manager produces when it runs or trains rules must reach the rule repository
right away, so that cost and usage reporting works on shared data and not on one computer. Today:

- Review usage records stay in the local outbox until the daily collection (default 18:00, decision 37). A computer
  that is off at that time, or a user who stops the manager, keeps them for days.
- Gym results (`evaluation/results/<rule-id>/<time>.json`, with every run's tokens and cost) are written into the
  user's rule folder and committed only by `gym release`; they are never pushed. Results of measurements without a
  release are lost for everyone else.
- Nothing reads the gym results for reporting, and the manager's reports show only the reviews saved on this computer
  (decision 56); team-wide numbers exist only in `yade stats show` on the command line.

The storage places stay as they are (owner: "we have everything in the right place, it only has to be pushed and the
statistics built on that data"): review usage on branch `yade-stats`, gym results under `evaluation/results/` on the
rule branch. The rule branch accepts changes only through pull requests; YADE creates the pull request and completes it
itself. Where a branch policy still needs a reviewer, an exception is configured in Azure DevOps, not in YADE.

## What Changes
- **Review usage, pushed after every review run:** when a review run of the manager (by hand or scheduled) ends, the
  manager runs the collection for that project's rule repository (as `yade stats collect`). One push per run, not per
  pull request. The daily collection stays and only picks up what could not be pushed (offline, no rights).
- **Gym results, pushed after every measurement through a pull request:** when a gym measurement (one rule or a batch)
  ends, YADE puts its result files on a new branch `yade-gym/<yyyyMMdd-HHmmss>` based on the rule branch, in a clone of
  its own (the user's rule folder and its unpushed rule edits stay untouched), opens a pull request into the rule branch
  and sets it to complete automatically (squash, delete the source branch). When the branch policies allow it, the
  pull request completes within seconds. When a policy blocks it (required reviewer, failed build), YADE says which one
  and leaves the pull request open with auto-complete on; the manager lists it until it is completed.
- `gym release` uses the same way for its commit (rule file and result), instead of a local commit the user has to
  push.
- **Reporting from the rule repository:** a new report "Costs and usage (team)" in the manager reads branch
  `yade-stats` and `evaluation/results/` of the rule branch (through the cache, not the user's working copy) and shows
  always the whole data (implicit fetch on opening, at most every 5 minutes, plus "Refresh"). It opens with a cost
  overview, cascaded year → month → rule → model, execution and training apart: actual cost, expected cost of the
  running month and the year, a budget estimate for the next year, cost per reviewed pull request; export as Markdown
  and CSV. Costs are estimates from the price list and say so. The existing personal reports stay.
- Command line: `yade gym measure` and `yade gym release` get `--no-push` (results stay local as today);
  `yade stats show` gets the training cost column.

## Capabilities

### New Capabilities
- `gym-results-push`: gym results and releases reach the rule branch through a pull request that completes itself.

### Modified Capabilities
- `rule-usage-stats`: the manager collects after every review run.
- `manager-reporting`: a team report on the data of the rule repository.

## Impact
- Code: `ReviewWorkflow` (collect after a run), new `RulePublisher` in `Yade.Core` (clone, branch, push) used by
  `GymService` and `GymRelease`, `AzureDevOpsHost` (create pull request, set auto-complete, read policy evaluations),
  `ReportingService` (team report), `StatsService.Show` (training cost), manager views.
- Rights of the manager user on the rule repository: Contribute, Create branch, Contribute to pull requests. Branch
  policies of the rule branch must let the user's own pull requests complete (exception for branches `yade-gym/*` or
  for the path `evaluation/results/`), configured by the Azure DevOps administrators.
- Supersedes part of decision 37 (collection once a day) and the gym statement "commit it with the rule when
  releasing". New decision 62.
- Docs: manual chapters 7 (gym), 8 (review), 9 (automation), 10 (reporting), 12 (troubleshooting), 13 and 15
  (command line, reference); decisions, roadmap.
