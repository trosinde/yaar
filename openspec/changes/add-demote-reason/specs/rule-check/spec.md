## ADDED Requirements

### Requirement: The reason is recorded
When the check takes a rule back to draft, it SHALL make one local commit for this rule with the reason in the message and SHALL not push.
When the rule file has uncommitted changes, it SHALL change the status without a commit and say so.

#### Scenario: Colleague looks later
- **WHEN** a released rule failed the check and the user pushed
- **THEN** the history of the rule file shows why it is a draft

#### Scenario: Uncommitted changes
- **WHEN** the rule file already had uncommitted changes
- **THEN** nothing is committed
