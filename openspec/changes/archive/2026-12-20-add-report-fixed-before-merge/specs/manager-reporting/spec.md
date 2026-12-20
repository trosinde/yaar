## ADDED Requirements

### Requirement: Fixed before merge
The quality report SHALL show the share of findings of the released rules in earlier commits of completed pull requests that are
gone in the review at the merge commit, with the findings and pull requests it rests on: as a card, as the column "Fixed before
merge" of the table by rule and in the Markdown export.

#### Scenario: Finding gone before the merge
- **WHEN** a completed pull request was reviewed at commit a with findings of DEMO-001 in `src/A.cs` line 10 and of DEMO-004 in `src/B.cs`, and at its merge commit c with a finding of DEMO-001 in `src/A.cs` line 12
- **THEN** the report counts 2 earlier findings, 1 gone, and the table by rule shows DEMO-004 "100 % (1 of 1)" and DEMO-001 "0 % (0 of 1)"

#### Scenario: No earlier review
- **WHEN** every completed pull request of the period was reviewed only at its merge commit
- **THEN** the card shows "–" and "no completed PR was reviewed at an earlier commit"

### Requirement: Review history
YAAR SHALL keep one saved review per pull request and source commit, at most 20 per pull request, besides the latest review.

#### Scenario: Review saved before the history
- **WHEN** a pull request has only a review saved before this change
- **THEN** that review counts as the latest one of its history and the report still opens
