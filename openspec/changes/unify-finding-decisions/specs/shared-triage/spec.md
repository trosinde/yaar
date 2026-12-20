## MODIFIED Requirements

### Requirement: Never post twice
A finding SHALL count as posted when a YAAR comment naming its rule stands at its file and line (± tolerance) on the pull
request and belongs to no nearer finding. Post SHALL then post nothing. Decisions on one pull request SHALL be made one after the other.
When Azure DevOps does not say which comments are there, nothing SHALL be posted or withdrawn.

#### Scenario: Already commented
- **WHEN** a YAAR comment for the finding is already on the pull request and the person presses P
- **THEN** the manager says "Already on pull request 42." and nothing is posted

#### Scenario: Same moment
- **WHEN** two people post the same finding at the same moment
- **THEN** one comment is on the pull request and the second person reads "Already on pull request 42."

#### Scenario: No answer
- **WHEN** Azure DevOps does not answer about the comments and a person posts a finding
- **THEN** nothing is posted and the person reads "Azure DevOps did not say which comments are on the pull request, so nothing was changed: <reason>"

## ADDED Requirements

### Requirement: A decision belongs to a place
A decision SHALL be kept with source commit, rule, file, line and, for several findings of one rule at the same line, which of
them it is. The number of a finding SHALL never be used to find it again.

#### Scenario: Review runs again
- **WHEN** finding 1 was skipped, the same commit is reviewed again and a new critical finding takes number 1
- **THEN** the new finding is open and the old one, now number 2, is skipped

### Requirement: Not changed unseen
A decision of somebody else that the person has not seen yet SHALL not be changed.

#### Scenario: Decided meanwhile
- **WHEN** Ada posted a finding after Ben opened the page and Ben marks it wrong
- **THEN** nothing changes and Ben reads "Finding 1 was decided meanwhile: posted by Ada. Look at it again before you change it."
