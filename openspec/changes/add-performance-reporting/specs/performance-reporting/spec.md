## ADDED Requirements

### Requirement: Review times are recorded
Every review SHALL record the time of each rule and of the whole run in the usage record; YAAR Web SHALL also record the
waiting time in the queue. Records without times SHALL be shown as "no time recorded", never as 0.

#### Scenario: Old record
- **WHEN** a report includes a review recorded before times were measured
- **THEN** its time shows "no time recorded" and it is left out of mean and longest time

### Requirement: Project performance report
Project admins SHALL see per period the reviews, reviewed and completed pull requests and the run time, and per rule
the runs, time, cost per review, findings and share marked wrong.

#### Scenario: Per rule
- **WHEN** a project admin opens Reporting › Performance for the last month
- **THEN** every rule that ran has one row with mean and longest time and cost per review

### Requirement: Marked rules
The report SHALL mark rules as removal candidates or as expensive by thresholds the project can set; marks SHALL never
change a rule.

#### Scenario: Rule without findings
- **WHEN** a rule found nothing in its last 50 reviews
- **THEN** it is marked "removal candidate" and its status stays unchanged

### Requirement: Server overview
Server admins of YAAR Web SHALL see one row per project with pull requests per period, reviews, run time, waiting time
and cost.

#### Scenario: Several projects
- **WHEN** a server admin opens Admin › Performance
- **THEN** every project has one row, sorted by total run time, with a link to its performance report
