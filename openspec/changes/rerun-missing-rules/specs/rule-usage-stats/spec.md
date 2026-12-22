## ADDED Requirements

### Requirement: Kept results are not counted again
The usage record of a repeated review SHALL hold only the rules that ran in it. Kept results SHALL add neither calls nor cost.

#### Scenario: Rerun of one rule
- **WHEN** one of three rules runs again
- **THEN** the new record has one entry and the cost report grows by the cost of this one call
