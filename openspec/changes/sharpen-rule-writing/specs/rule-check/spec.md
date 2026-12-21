## ADDED Requirements

### Requirement: Check of existing rules
The skill `yaar-rule-check` SHALL judge one rule, a category or all rules against the best practices, SHALL quote the rule for every
finding, SHALL show the worst rule first with the next step, and SHALL change nothing without the user's yes.

#### Scenario: Entry check
- **WHEN** the user asks to check all rules of a project
- **THEN** the skill shows one table with result, biggest point and next step per rule and no file changed

#### Scenario: Well built rule
- **WHEN** no point of the list is weak or wrong
- **THEN** the rule is green and the skill says that only the gym shows whether it hits

### Requirement: Final check
The skills that write, change or release a rule SHALL run the check on it before it is measured or released.

#### Scenario: New rule
- **WHEN** `yaar-new-rule` has written a draft that loads
- **THEN** it runs the check and solves the open points with the user before it offers the gym
