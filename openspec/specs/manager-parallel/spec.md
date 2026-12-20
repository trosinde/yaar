# manager-parallel Specification

## Purpose

How many model calls the manager makes at the same time, for reviews by hand, the automation and the gym. Introduced by `add-manager-parallel`.

## Requirements

### Requirement: Model calls at the same time
Settings SHALL offer "Model calls at the same time" from 1 to 16 (default 4). Reviews by hand, automatic runs and
measurements SHALL use it; pull requests SHALL stay reviewed one after the other.

#### Scenario: Lower limit for a slow endpoint
- **WHEN** the user sets 2
- **THEN** a review calls the model for at most 2 rules at the same time and a measurement makes at most 2 calls at
  the same time

#### Scenario: Out of range
- **WHEN** the user enters 0 or 20
- **THEN** nothing is saved and the page says that 1 to 16 is allowed
