## ADDED Requirements

### Requirement: Candidates another tool finds exactly
YAAR SHALL mark a candidate that an analyzer, an architecture test or a scanner finds exactly, SHALL name the tool in every client
and SHALL not preselect it. The person SHALL still be able to choose it.

#### Scenario: Countable problem
- **WHEN** the model names "analyzer" for a new candidate
- **THEN** its line says "Better checked by an analyzer than by a rule." and it is not ticked

#### Scenario: Older analysis
- **WHEN** an analysis kept from before has no such mark
- **THEN** its candidates are shown and ticked as before
