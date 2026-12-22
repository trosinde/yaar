## MODIFIED Requirements

### Requirement: Scheduled reviews
A project SHALL have "Review new pull requests and new commits automatically", off by default, with an interval in
minutes. A rule with a valid result for the current commit of a pull request SHALL not run again.

#### Scenario: Unchanged pull request
- **WHEN** the schedule runs and every rule has a valid result for the current commit of pull request 42
- **THEN** no review of pull request 42 is queued

#### Scenario: New rule
- **WHEN** a rule was pushed to the rule repository after pull request 42 was reviewed
- **THEN** the next schedule queues a review of pull request 42 that runs only this rule
