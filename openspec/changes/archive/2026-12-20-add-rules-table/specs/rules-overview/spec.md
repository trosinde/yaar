## ADDED Requirements

### Requirement: Rule table
`yaar rules list --table` SHALL print one Markdown table per category with rows numbered across the whole list and the
columns #, Rule, Title, Status, In review, Severity, Cases bad / good, Last measurement and Next.

#### Scenario: Demo rules
- **WHEN** `yaar rules list demo --table` runs
- **THEN** every category has a heading and a table, the numbers run from 1 without gaps, DEMO-001 shows `draft`,
  `no` and `measure`, DEMO-003 shows `yes`

### Requirement: Active rules
`yaar rules list --active` SHALL show only enabled rules with status observe or released.

#### Scenario: Demo rules
- **WHEN** `yaar rules list demo --active` runs
- **THEN** only DEMO-003 and DEMO-004 are listed

### Requirement: Skills show the table unchanged
The skills yaar-rules, yaar-review and yaar-gym SHALL show the table as printed and SHALL let the user pick a rule by number or id.

#### Scenario: Asking for active rules
- **WHEN** the user asks for the active rules of a project
- **THEN** the agent runs `yaar rules list --project <name> --table --active` and shows its output unchanged
