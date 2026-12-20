# rules-overview Specification

## Purpose

The table of all rules with category, status, level, cases, last measurement and the next step. Introduced by `add-rules-table`.

## Requirements

### Requirement: Rule table
`yade rules list --table` SHALL print one Markdown table per category with rows numbered across the whole list and the
columns #, Rule, Title, Status, In review, Severity, Cases bad / good, Last measurement and Next.

#### Scenario: Demo rules
- **WHEN** `yade rules list demo --table` runs
- **THEN** every category has a heading and a table, the numbers run from 1 without gaps, DEMO-001 shows `draft`,
  `no` and `measure`, DEMO-003 shows `yes`

### Requirement: Active rules
`yade rules list --active` SHALL show only enabled rules with status observe or released.

#### Scenario: Demo rules
- **WHEN** `yade rules list demo --active` runs
- **THEN** only DEMO-003 and DEMO-004 are listed

### Requirement: Skills show the table unchanged
The skills yade-rules, yade-review and yade-gym SHALL show the table as printed and SHALL let the user pick a rule by number or id.

#### Scenario: Asking for active rules
- **WHEN** the user asks for the active rules of a project
- **THEN** the agent runs `yade rules list --project <name> --table --active` and shows its output unchanged

### Requirement: Table by default
`yade rules list` SHALL print the rule tables without an option and SHALL print one line per rule with `--plain`.

#### Scenario: No option
- **WHEN** `yade rules list demo` runs
- **THEN** the output has a heading and a numbered table per category

#### Scenario: Plain
- **WHEN** `yade rules list demo --plain` runs
- **THEN** the first line starts with `DEMO-001  draft  L2  major  cases 1 bad / 2 good  not measured  next: measure`

### Requirement: Readable in a console
`yade rules list` SHALL print a framed table with aligned columns when it writes to a console.

#### Scenario: Console
- **WHEN** `yade rules list demo` runs in a console
- **THEN** each category has its name and a table framed by `+---+` lines whose rows all have the same length

### Requirement: One table with the category
`yade rules list` SHALL print one table for all rules, sorted by category and id, with the columns `#`, `Rule`,
`Category`, `Title`, `Status`, `In review`, `Severity`, `Cases bad / good`, `Measured`, `Next`.

#### Scenario: Demo rules
- **WHEN** the owner runs `yade rules list --project demo`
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
