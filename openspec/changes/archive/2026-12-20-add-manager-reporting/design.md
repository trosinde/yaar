# Design: add-manager-reporting

## Context
Saved reviews (one per pull request, the latest commit), triage decisions (decision 53) and the usage statistics of the
rule repository exist. Azure DevOps lists completed pull requests with reviewers and votes, and comment threads with a
state.

## Decisions

### D1 Data
Reports read the saved reviews and triage decisions of the project's repository on this computer. Team-wide numbers
stay with `yaar stats show`. Thread states are read only on request (one call per pull request with posted comments).

### D2 Quality report
Pull requests of the period: completed by close date, open by creation. "New" = no saved review at the current source
commit. Completed: released rules (their last merge source commit is read; when Azure DevOps no longer has it, the
run counts as not done). Open: observe and released, so the queue is not emptied. Released findings only in the
numbers. Month of a pull request: close date or creation date. Hotspots: folder of the file, at most three levels.
Estimate: model calls of the released rules × new pull requests; USD from the mean cost per call of the saved reviews,
when known.

### D3 Effectiveness and readiness
Per rule: reviews = saved reviews with the rule; applicable = outcome checked or finding; precision = posted / (posted
+ wrong). Ready = observe, applicable ≥ `minPullRequests`, precision ≥ `minPrecision` (per rule or global). Noisy =
precision < `noisyPrecision` with at least 3 decisions. Never applicable / no finding from `stats.minReviews` reviews
on. Further checklist points: wrong findings went into the gym; `## Examples` in the rule; won't-fix threads.

### D4 Coverage
A completed pull request has a review when the group voted (its own entry or `votedFor`), or, without a group, a person
other than the author voted. Rows: critical or major findings of saved reviews of pull requests without a review,
one row per pull request, rule and folder. The group is kept per project in `manager.json`.

### D5 Release question
`ReleaseViewModel` asks "<id> is not ready yet (…) – release anyway?" when an observe rule is released as released and
the first two readiness points are not met.

## Risks / Trade-offs
- Saved reviews keep only the latest commit of a pull request, so "fixed before merge" is not measured yet.
- Squash-merged pull requests whose branch is gone may no longer have their source commit; such runs count as not done.
