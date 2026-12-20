## ADDED Requirements

### Requirement: Costs in the browser
Reporting › Costs SHALL show admins of the project and server admins the costs of the project's rule repository as the manager
does: a monthly chart of execution and training, years, months, rules of a month, calls without price, projections and the
section "Rule development and training budget". Calls without a price SHALL be named and never added as 0. The page SHALL
download as Markdown and CSV.

#### Scenario: Project admin
- **WHEN** a project admin opens Reporting › Costs of the demo project
- **THEN** the page "Costs" shows the years with "Execution USD", "Training USD" and "Total USD" and the chart "Cost per month"

#### Scenario: Reviewer
- **WHEN** a reviewer opens `/reporting/costs` of a project with a role in it
- **THEN** the page says "You have no access to this page." with status 403 and the side bar has no entry "Costs"

#### Scenario: Planned rules
- **WHEN** an admin enters 10 under "New rules planned for next year" and clicks "Use in projection"
- **THEN** the projection of the next year includes the training of 10 rules at the mean cost per rule

### Requirement: Costs over all projects
Server admins SHALL see one table with the costs per project for the running month, the running year and the projection of
the year, and the sum; projects that share a rule repository SHALL be counted once in the sum and marked.

#### Scenario: Two projects, one rule repository
- **WHEN** two projects use the same rule repository and a server admin opens the costs of all projects
- **THEN** both rows show the same costs with the mark "shared rule repository" and the sum counts them once
