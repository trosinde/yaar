# Proposal: add-review-batch-skill

## Why
The owner wants to run all open pull requests of a project against the rules that run in a review, filtered first by
category and then by status, in one go – the same way `yaar-gym-batch` works through rules – and see the result as one
matrix (pull requests × rules) instead of reading through every finding. Today `yaar review run` reviews one pull
request at a time, has no category filter, and running rules one by one with `--rule` does not work: each run
overwrites the saved review of that pull request (`<repo>-pr<id>.json`), so `apply` would only see the last rule.

## What Changes
- **Filters on `yaar review run`** (in this order, all optional):
  1. `--category <name>`: only rules of that category (folder below `rules/`).
  2. `--status <observe|released>`: only rules with that status. Default stays observe and released (decision 21).
  Both combine with each other and with `--set`; neither is allowed together with `--rule`.
- **New command `yaar review overview --project <name> --pr <id>[,<id>…]`**: reads the saved reviews (no model call)
  and prints a matrix of pull requests (rows) and rules (columns). Default: only what needs attention – pull requests
  with findings and rules with a hit, a traffic light per pull request, the rest in one line each. `--all`: the full
  matrix with every pull request and rule. Markdown when the output goes to an agent or a file, a framed table in a console (like `yaar rules list`).
- **New skill `yaar-review-batch`** (shipped with yaar, installed by `yaar setup`): asks for category and status,
  takes the open pull requests into the project's target branch (`yaar review prs`), asks once for the whole batch with
  the most model calls it can take, runs `yaar review run` per pull request without asking and without posting, then
  shows the matrix of `yaar review overview` unchanged. Details only when the user asks for a pull request or a cell;
  going through and posting findings stays `yaar-review`.
- Decision 42.

## Not in this change
Skipping unchanged pull requests, the scheduled run and the quality report over a period stay in `add-batch-review`
(roadmap 9). The pipeline step stays `add-pipeline` (roadmap 10).

## Capabilities

### New Capabilities
- `review-batch`: several open pull requests against a filtered rule set with one confirmation, result as a matrix.

### Modified Capabilities
- `local-review`: rule selection by category and status.

## Impact
`src/Yaar.Core/Review/Reviewer.cs` (`Select`), `src/Yaar.Cli/ReviewCommand.cs` (options, `overview`), `CommandLine.cs`
(usage), tests, `skills/yaar-review-batch/SKILL.md`, setup test, `docs/review.md`, manual chapters 8 and 11,
decision 42.
