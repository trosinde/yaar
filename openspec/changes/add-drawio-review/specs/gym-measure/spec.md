## ADDED Requirements

### Requirement: Diagrams in pull request cases
A pull request case SHALL give the model the same text of draw.io diagrams in PNG files as a review.

#### Scenario: Case with a diagram
- **WHEN** a case is a pull request that changes the diagram in `docs/context.png`
- **THEN** the model gets the change of the diagram as text
