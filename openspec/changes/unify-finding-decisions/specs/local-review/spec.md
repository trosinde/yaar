## ADDED Requirements

### Requirement: Apply posts once and keeps the decision
`yaar review apply` SHALL post a finding only when no YAAR comment for it is on the pull request, SHALL print "Already on pull
request <id>: <finding>" otherwise, and SHALL keep the decision next to the saved review for the manager on the same computer.

#### Scenario: Twice
- **WHEN** `yaar review apply --pr 42 --finding 1` runs twice
- **THEN** one comment is on the pull request and the second run prints "Already on pull request 42: [1] …" with exit code 0
