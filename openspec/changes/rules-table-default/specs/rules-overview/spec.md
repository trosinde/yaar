## ADDED Requirements

### Requirement: Table by default
`yade rules list` SHALL print the rule tables without an option and SHALL print one line per rule with `--plain`.

#### Scenario: No option
- **WHEN** `yade rules list demo` runs
- **THEN** the output has a heading and a numbered table per category

#### Scenario: Plain
- **WHEN** `yade rules list demo --plain` runs
- **THEN** the first line starts with `DEMO-001  draft  L2  major  cases 1 bad / 2 good  not measured  next: measure`
