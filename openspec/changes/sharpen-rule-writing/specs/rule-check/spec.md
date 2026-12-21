## ADDED Requirements

### Requirement: Check of existing rules
The skill `yaar-rule-check` SHALL judge one rule, a category or all rules against the best practices, SHALL quote the rule for every
finding, SHALL show the worst rule first with the next step, and SHALL change the text of a rule only with
the user's yes.

#### Scenario: Entry check
- **WHEN** the user asks to check all rules of a project
- **THEN** the skill shows one table with result, biggest point and next step per rule and no rule text changed

#### Scenario: Well built rule
- **WHEN** no point of the list is weak or wrong
- **THEN** the rule is green and the skill says that only the gym shows whether it hits

### Requirement: A failed check takes the rule back to draft
A rule with status `observe` or `released` that fails the check SHALL go back to `draft` without a question, as a local change that is
neither committed nor pushed, and the skill SHALL name each such rule with its old status, the quote and the reason. A failed check
SHALL also stop the release of a rule.

#### Scenario: Red
- **WHEN** a released rule fails because it needs all callers of a method
- **THEN** its status is `draft` in the rule folder, nothing is committed, and the skill says that it counts after the push

#### Scenario: Yellow
- **WHEN** the points of a released rule are weak but not wrong
- **THEN** its status stays

#### Scenario: Batch
- **WHEN** a draft rule fails the check and an older measurement had passed gate 1
- **THEN** the batch skips the rule and does not release it

### Requirement: Final check
The skills that write, change or release a rule SHALL run the check on it before it is measured or released.

#### Scenario: New rule
- **WHEN** `yaar-new-rule` has written a draft that loads
- **THEN** it runs the check and solves the open points with the user before it offers the gym
