## ADDED Requirements

### Requirement: Costs read in few git commands
Reading the costs SHALL NOT start a git command per rule.

#### Scenario: Many rules
- **WHEN** the rule repository has 60 rules
- **THEN** two git commands read when every rule was created and released
