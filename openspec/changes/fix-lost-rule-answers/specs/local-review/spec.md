## ADDED Requirements

### Requirement: Failed and limited rules are visible
A review SHALL record the tokens and the cost of a rule whose call failed after the model answered. It SHALL show which rules answered at the
reading limit.

#### Scenario: Failed rule has a cost
- **WHEN** a rule fails because the model did not return a JSON object after using tokens
- **THEN** the review lists the rule as failed and its tokens and cost count in the cost of the review

#### Scenario: Rule at the limit
- **WHEN** a rule finds nothing and its answer was given at the reading limit
- **THEN** the rule stands under "Nothing found" with the note "reading limit reached"

#### Scenario: Review saved before
- **WHEN** a saved review has no information about the limit
- **THEN** it loads and shows no note
