# rules-table Specification

## Purpose

Shows the classification of every rule, level and severity, in the rule overview.

## Requirements

### Requirement: Level column
`yaar rules list` SHALL show the level of every rule in a column `Level` directly before `Severity`.

#### Scenario: Demo rule
- **WHEN** the owner runs `yaar rules list --project demo`
- **THEN** the row of DEMO-001 shows `L2` in Level and `major` in Severity
