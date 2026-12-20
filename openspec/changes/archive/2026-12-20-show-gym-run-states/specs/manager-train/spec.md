## ADDED Requirements

### Requirement: States of a gym run
The gym page SHALL show for every run whether it did what it should, ran but did not, was skipped, did not reach the model, or still waits. Each state SHALL have a shape of its own, not only a colour, and SHALL be explained in the legend.

#### Scenario: A case is missed
- **WHEN** a model runs a bad case five times and finds nothing
- **THEN** the five boxes have a red outline and "0 of 5" stands below them

#### Scenario: Cases after a failed gate
- **WHEN** the model then stops early because gate 1 can no longer be passed
- **THEN** the boxes of its remaining cases are dashed, with "skipped, gate 1 failed" below them
