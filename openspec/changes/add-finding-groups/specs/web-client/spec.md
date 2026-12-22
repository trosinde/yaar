## ADDED Requirements

### Requirement: Groups in YAAR Web
YAAR Web SHALL show, decide and post groups of findings like the manager. Only admins of the project SHALL group saved reviews afterwards, after the estimate.

#### Scenario: Reviewer decides a group
- **WHEN** a reviewer posts a group of three places
- **THEN** one comment is on the pull request and all three are decided

#### Scenario: Reviewer and cost
- **WHEN** a reviewer opens "Last run"
- **THEN** "Group findings" is not offered
