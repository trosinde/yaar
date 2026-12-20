# Design: add-rule-usage-stats

## Context
`Reviewer.ReviewAsync` already decides per rule: rules without a matching changed file are skipped before any model
call (`Skipped`, "no matching files"), the others get one model call each; findings and errors are collected, tokens
are known per call but only the summed cost is kept. The review result is saved per pull request below the YAAR data
folder (`ReviewStore`). Rule repositories are a folder or a URL with a rule branch (`Project.Rules`,
`RulesRepository`, `RulesBranch`); the repository cache (`RepoCache`) already holds blobless clones and worktrees.
Reviews will also run in a pipeline (`add-pipeline`), where the machine is gone after the run.

## Goals / Non-Goals

**Goals:**
- Per rule, from normal reviews: applied or not, findings or not, tokens and cost.
- Recording without network, collecting on its own schedule, both safe to repeat.
- One shared place per rule repository, readable by everyone who has the rule repository.

**Non-Goals:**
- Quality of findings (confirmed or false positive): a later extension can add the outcome of `review apply` and
  `review false-positive` to the same records.
- Automatic switching off of rules; YAAR only marks, the owner decides.
- Gym runs and single-rule runs (rule development and improvement).
- Dashboards; `stats show --json` is the hand-over point.

## Decisions

### D1 Record: one JSON file per review
```json
{ "id": "<guid>", "time": "2026-12-18T12:41:47Z", "origin": "local", "yaar": "0.1.0+3b37958",
  "rulesRepository": "https://dev.example.local/org/project/_git/rules", "rulesCommit": "<sha>",
  "repository": "https://dev.example.local/org/project/_git/app", "pullRequest": 15, "sourceCommit": "<sha>",
  "rules": [ { "id": "API-006", "outcome": "checked", "findings": 0, "model": "copilot/gpt-6.2-sol",
               "inputTokens": 5210, "outputTokens": 140, "costUsd": null } ] }
```
`origin` is `pipeline` when `TF_BUILD` is set. The `Reviewer` keeps one entry per rule (today only `Skipped` and a
summed cost); the entries become part of `ReviewResult` as an optional list, so older saved reviews still load.
Alternative: one line per rule in a shared JSON Lines file. Rejected: several computers appending to one file
conflict in git; one file per review never does.

### D2 Outbox below the YAAR data folder
`<LocalApplicationData>/yaar/stats/outbox/<id>.json`, overridable with `YAAR_STATS` (same pattern as
`YAAR_REVIEWS`). Written at the end of `review run`, after the review result is saved; any IO error becomes a
warning. The record names its rule repository URL, so `collect` without `--project` knows where each record goes and
a pipeline needs no `projects.json`. Rule folders without a remote `origin` cannot share statistics: the review writes
no record and says so.

### D3 Branch `yaar-stats` in the rule repository, written through the cache
Records are stored as `records/<yyyy>/<MM>/<time>-<id>.json` on a branch that contains only records (orphan branch,
no rule files), so the rule branch, its pull request policies and the user's working copy stay untouched. `collect`
works in a small clone of its own per rule repository below the statistics folder (`stats/repos/`), which only ever
checks out `yaar-stats`: fetch the branch (start it as an orphan branch when missing), copy the records that are not
there yet (by id), one commit "yaar stats: <n> records", push. A failed push (usually someone else pushed) starts
again from the branch's new state, at most three attempts; records are new files, so this cannot conflict. Only
records that are on the branch afterwards are deleted from the outbox.
Commit author: the user's git identity; when git has none (pipeline agent), `YAAR <yaar@localhost>` for this commit
only.
Alternatives: pipeline artifacts (deleted with the run's retention, typically 30 days, scattered over runs); the rule
branch itself (every review would add commits to the branch whose history is the rule history, and branch policies
would block the push); a database or service (something new to run). Rejected.

### D4 Collect is its own command
Recording happens in every review; collecting is `yaar stats collect`, so it can run where it fits: a scheduled task
on the owner's computer (the same mechanism as the planned batch review, decision 17), a pipeline step after the
review (`add-pipeline` adds it to the template), or by hand. No input, plain exit codes: 0 all collected, 1 some
records left in the outbox.

### D5 Show aggregates on read
`yaar stats show` fetches `yaar-stats` into the same clone, reads its record files, adds the records of the local
outbox for the same rule repository (not collected yet), filters by `--since`, and joins them with the rules
currently in review in the rule folder. Counting per rule: reviews = records that contain the rule; applicable = outcome `checked` or `finding`;
errors are counted but not as applicable. Marks only from `stats.minReviews` reviews on (default 20, in `yaar.json`).
Records of rules that no longer exist are summed in one line "rules no longer in review".

## Risks / Trade-offs
- [Push rights] Whoever runs `collect` needs write access to the rule repository; in a pipeline the build identity
  needs "Contribute" and "Create branch" for `yaar-stats` → document the branch-level permission; without it collect
  fails with a clear message and the records stay.
- [A rule changes, old numbers stay] After narrowing `applies_to` the old reviews still count → `--since` shows the
  time after the change; the record keeps `rulesCommit` for a later per-version view.
- [Branch grows] About 200 bytes per rule and review; 50 rules and 2000 reviews a year are about 20 MB → blobless
  clone keeps fetches small; compaction (one file per month) can come later without changing the format.
- [Outbox on a pipeline agent] Lost when collect is not run in the same job → the pipeline template runs collect in
  the same job (`add-pipeline`).

## Migration Plan
Nothing to migrate: the branch is created by the first `collect`. Switching off: `"stats": { "enabled": false }` in
`yaar.json`; deleting the branch removes all statistics.
