## ADDED Requirements

### Requirement: Numbers on To do
To do SHALL show the share of pull requests reviewed in the last 8 weeks with a critical or major finding of a released rule,
compared with the 8 weeks before, with a link to the quality report, and the cost and model calls of today's reviews, read from
the saved reviews without a call to Azure DevOps.

#### Scenario: Quality improved
- **WHEN** 1 of 3 pull requests reviewed in the last 8 weeks and 1 of 2 in the 8 weeks before had a critical or major finding
- **THEN** To do shows "33 %" and "▼ 17 pts against the 8 weeks before · 3 PRs"

#### Scenario: Today
- **WHEN** two reviews today cost 0.10 and 0.05 USD with 3 model calls
- **THEN** To do shows "0.15 USD" and "3 model calls in reviews"
