## ADDED Requirements

### Requirement: Quality report
The quality report SHALL list the pull requests of a period, review the new ones after a question with an estimate
(completed with released rules, open with observe and released, unchanged skipped), and show for released findings:
share with critical or major, findings per pull request, cost, pull requests per month by worst finding, findings by
level, hotspots by path, a table by rule and the most notable pull requests; it SHALL export as Markdown.

#### Scenario: Second run
- **WHEN** the report was reviewed and nothing changed
- **THEN** no pull request is new and nothing is reviewed again

### Requirement: Rule effectiveness
Rule effectiveness SHALL show per rule in review the reviews, applicable share, findings, the user's decisions with
precision, cost and, on request, the states of the posted comment threads, with the marks ready for released, noisy,
works, never applicable and no finding.

#### Scenario: Ready observe rule
- **WHEN** an observe rule was applicable on as many pull requests as required and its precision reaches the threshold
- **THEN** it is marked "ready for released" and the panel offers "Release as released"

### Requirement: Release thresholds
`yaar.json` SHALL accept under `release` the values `minPullRequests`, `minPrecision`, `noisyPrecision` and per-rule
values under `rules`. Releasing an observe rule as released that is not ready SHALL ask whether to release anyway.

#### Scenario: Per rule
- **WHEN** `release.rules.DEMO-003.minPullRequests` is 1
- **THEN** DEMO-003 needs one applicable pull request, other rules the global value

### Requirement: Review coverage
Review coverage SHALL count the completed pull requests of a period, those with a vote of the reviewer group (or of
anyone but the author without a group), per month, and list those merged without such a review where YAAR found
critical or major, with their path; persons SHALL not be ranked.

#### Scenario: Group vote
- **WHEN** pull request 41 was approved by the group and 40 only by its author
- **THEN** one of two has a review and the critical finding of 40 is listed
