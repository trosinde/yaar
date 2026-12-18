# Proposal: add-rule-usage-stats

## Why
Once many rules review pull requests, the owner cannot see whether a rule is ever used. A rule whose files never
change costs nothing, but a rule that is checked on every pull request and never finds anything spends tokens on
every run. "No finding" alone is not the signal; what matters is whether a rule applied at all and whether it ever
found something. The statistic has to come from normal reviews, without extra work.

## What Changes
- Every review records, per rule, what happened: **not applicable** (no changed file matches `applies_to`, no model
  call), **checked** (the model was asked, no finding), **finding** (number of findings), **error**. With model,
  tokens and cost. No code, no finding text, no names of people: only ids and counts.
- Recording is implicit and local: `yade review run` writes one small record file per review into a local outbox. It
  never needs the network and never makes a review fail.
- `yade stats collect [--project <name>]` is a separate command that moves the outbox into the rule repository, on its
  own branch `yade-stats`, one file per review. It can run on its own schedule: the operating system's task scheduler,
  a pipeline step, or by hand. It is safe to run any time and repeatedly; a record is never stored twice.
- `yade stats show [--project <name>] [--since <date>] [--json]` reads that branch and prints one row per rule:
  reviews, applicable, checked without finding, with finding, findings, tokens, cost, last time applicable. It marks
  **never applicable** and **applicable, never a finding** once enough reviews exist (default 20), so the owner
  can decide to narrow `applies_to`, lower the model or switch the rule off.
- Single-rule runs (`yade review run --rule`, rule development and improvement) and gym runs are not counted; they
  would distort the picture.

## Capabilities

### New Capabilities
- `rule-usage-stats`: recording per review which rules applied and found something, collecting the records into the
  rule repository, and the per-rule usage view.

### Modified Capabilities
None.

## Impact
- New: record writer in the review, outbox below the YADE data folder, `yade stats collect`, `yade stats show`.
- Rule repository: a new branch `yade-stats` written by YADE; the rule branch is not touched. Pushing needs write
  access to the rule repository for whoever runs `collect` (the user locally, the build identity in a pipeline).
- `yade.json` of the rule repository: optional `stats.enabled` (default true) and `stats.minReviews` (default 20).
- Docs: manual chapter on reviews, reference, decision 37, roadmap.
