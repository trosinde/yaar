## Purpose
Shows every rule of a project in one narrow table with its category, state, cases, last measurement and next step.

## ADDED Requirements

### Requirement: One table with the category
`yaar rules list` SHALL print one table for all rules, sorted by category and id, with the columns `#`, `Rule`,
`Category`, `Title`, `Status`, `In review`, `Severity`, `Cases bad / good`, `Measured`, `Next`.

#### Scenario: Demo rules
- **WHEN** the owner runs `yaar rules list --project demo`
- **THEN** there is one header row, and the row of DEMO-001 shows `code` in Category

### Requirement: Short measurement column
The column `Measured` SHALL show the date of the last measurement followed by `✓ <model>` when a model passed or
`✗ bad <hit>/<bad cases>, good <clean>/<good cases>` when none did, and `-` when the rule was never measured.

#### Scenario: Model passed
- **WHEN** the last measurement of a rule proposed `gpt-4.1-mini` on 2026-12-18
- **THEN** its Measured cell is `2026-12-18 ✓ gpt-4.1-mini`

#### Scenario: Never measured
- **WHEN** a rule has no measurement
- **THEN** its Measured cell is `-`
