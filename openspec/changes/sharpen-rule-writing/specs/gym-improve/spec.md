## MODIFIED Requirements

### Requirement: Fixed order of checks
The skill `yaar-gym-improve` SHALL check a rule that fails gate 1 in this order and stop at the first check that
applies: overlap with another rule, what the model sees, too specific or too general, the test case.

#### Scenario: Overlap
- **WHEN** another rule finds the same problem
- **THEN** the skill proposes to merge the two rules or to retire one and does not tune the rule text

#### Scenario: The model does not see it
- **WHEN** the rule needs a file that is neither in the change nor named in the rule
- **THEN** the skill proposes wider `applies_to`, a fact in `Context` or a file to read before any change of the wording

#### Scenario: Too specific
- **WHEN** the bad case is missed and the findings do not mention the problem
- **THEN** the skill says "too specific", names the run that shows it and proposes a more general rule text as a diff

#### Scenario: Too general
- **WHEN** findings land at the wrong place or on a good case
- **THEN** the skill says "too general", names the run that shows it and proposes sharper `Fail when` or `Do not flag`
  text as a diff

#### Scenario: The case is the problem
- **WHEN** neither overlap nor a too specific or too general rule explains the misses
- **THEN** the skill writes synthetic cases with the user and adds them with `yaar gym add-case`, a bad case and where
  possible a similar good case
