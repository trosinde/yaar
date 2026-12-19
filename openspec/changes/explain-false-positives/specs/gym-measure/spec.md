## ADDED Requirements

### Requirement: Cases from reviews
The gym SHALL read the cases below `evaluation/feedback/` like those of `evaluation/expected-findings.md`. The same case from several
people SHALL count once. A new file SHALL make older measurements of its rule, and only of that rule, out of date.

#### Scenario: False positive measured
- **WHEN** a rule has a feedback file and is measured
- **THEN** the place is a good case: a finding there is a false positive

#### Scenario: Two people, one finding
- **WHEN** two people mark the same finding wrong with different comments
- **THEN** both files stay and the gym measures the case once
