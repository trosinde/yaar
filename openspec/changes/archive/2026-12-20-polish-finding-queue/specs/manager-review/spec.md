## ADDED Requirements

### Requirement: Rules in this review
The finding queue SHALL show for the pull request of the current finding what every rule of the review did: the number of
findings, "nothing found", "no matching file" or "failed", rules with findings first.

#### Scenario: Three rules
- **WHEN** a review of pull request 42 ran DEMO-001 with 2 findings, DEMO-003 without a finding and DEMO-004 without a matching file
- **THEN** the queue shows "Rules in this review: DEMO-001 2 findings · DEMO-003 nothing found · DEMO-004 no matching file"

#### Scenario: Older review
- **WHEN** the review was saved before the rules of a review were recorded
- **THEN** the line is not shown
