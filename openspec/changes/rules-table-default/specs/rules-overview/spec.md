## ADDED Requirements

### Requirement: Table by default
`yade rules list` SHALL print the rule tables without an option and SHALL print one line per rule with `--plain`.

#### Scenario: No option
- **WHEN** `yade rules list demo` runs
- **THEN** the output has a heading and a numbered table per category

#### Scenario: Plain
- **WHEN** `yade rules list demo --plain` runs
- **THEN** the first line starts with `DEMO-001  draft  L2  major  cases 1 bad / 2 good  not measured  next: measure`

### Requirement: Readable in a console
`yade rules list` SHALL print aligned columns without Markdown pipes when it writes to a console.

#### Scenario: Console
- **WHEN** `yade rules list demo` runs in a console
- **THEN** each category has its name, a header line, a dashed line and rows whose columns line up
