## ADDED Requirements

### Requirement: Review times are recorded
Every review SHALL record the time of each rule and of the whole run in the usage record. Records without times SHALL be
shown as "no time recorded", never as 0.

#### Scenario: Old record
- **WHEN** a report includes a review recorded before times were measured
- **THEN** its time shows "no time recorded" and it is left out of mean and longest time

### Requirement: Project performance report
Project admins SHALL see per day, week, month and year the reviews, reviewed pull requests, run time and cost, and per
rule the runs, time, share of the run time, cost per run, findings and last finding. Reading it SHALL cost nothing.

#### Scenario: Per rule
- **WHEN** a project admin opens Reporting › Performance
- **THEN** every rule that a model checked in the last year has one row with mean and longest time and cost per run

#### Scenario: Reviewer
- **WHEN** a reviewer of the project opens Reporting › Performance in YAAR Web
- **THEN** the server answers 403, as for the costs

### Requirement: Marked rules
The report SHALL mark rules as removal candidates (no finding in the last 50 runs) or as expensive (costliest or
slowest tenth); marks SHALL never change a rule.

#### Scenario: Rule without findings
- **WHEN** a rule found nothing in its last 50 runs
- **THEN** it is marked "removal candidate" and its status stays unchanged

### Requirement: Server overview
Server admins of YAAR Web SHALL see one row per project with reviews per week and year, pull requests, run time, cost
and marked rules.

#### Scenario: Several projects
- **WHEN** a server admin opens Admin › Performance
- **THEN** every project has one row, sorted by total run time, with a link to its performance report
