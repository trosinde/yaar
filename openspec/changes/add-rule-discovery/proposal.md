# Proposal: add-rule-discovery

## Why

The best source of new rules is what the architects already write in pull requests. Today a rule from review comments
is hand work: find the comments, group them, write the rule, build test cases. Owner request of 19.12.2026, concept
document "YADE – Skill «Regelfindung» aus Review-Kommentaren"; roadmap row 7, source "review comments" (training case
1a "new rule from reviewer comments").

## What Changes

- `PullRequestThread` carries the author (display and unique name), the date and whether a person wrote it (text
  comment, not deleted, no system thread).
- Core `ReviewComments`: everyone who opened a review thread (alphabetical, no counts) and the threads of chosen people
  as `DiscoveredComment` without any name. Dropped: YADE's own comments, bots, system threads, short remarks, the
  author's threads in their own pull request.
- `yade.json` key `discovery`: `reviewers` (name and id), `minComments` (3), `minPullRequests` (2).
- Application `DiscoveryService`: scan of the completed pull requests of a period, chosen people read and written,
  collect into `comments.jsonl` of the local data folder (`YADE_DISCOVERY`), `--since-last`, estimate in tokens and USD
  with the default model.
- Command line `yade rules discover reviewers|collect` (`--project` fills root, repository and target branch).
- Manager: Train › New rules (was a planned page): period 3/6/12 months, scan on opening, ticks saved at once, filter,
  Select all / Clear, "Find candidates in OpenCode" (collect as a job, then OpenCode with the skill).
- Skill `yade-rule-discovery`: estimate and yes, read, group, check against the rules, table, write chosen drafts in
  English via `yade-new-rule`, test cases from the comments, measure, protocol `evaluation/discovery.md`.
- Later, not in this change: reading the candidates in the manager itself (own service with a model call) instead of
  OpenCode; the line "Rule discovery: N reviewers" in Settings › Projects.

## Impact

- Capability `rule-discovery` (new). Core `AzureDevOpsHost.ThreadsAsync`, `ReviewComments`, `YadeConfig`; Application
  `DiscoveryService`, `RuleConfigFile`; CLI `RulesCommand.Discover`; manager page New rules; skill. Decision 64,
  roadmap row 7, manual chapters 04, 06 and 13.
- Open: IT approval that review comments go to the model (same question as the review itself).
