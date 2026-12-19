## ADDED Requirements

### Requirement: Findings list with drill-down
"Go through findings" SHALL show all findings in a list and the chosen one beside it, SHALL move with Previous / Next
and the keys J / K, and SHALL show each decision in the list.

#### Scenario: Next finding
- **WHEN** the user presses J on the first of 15 findings
- **THEN** the second one is shown and selected in the list

### Requirement: Content rendered, not raw
The manager SHALL render Markdown from the core (finding text, comment, overview, rule text, wiki page) and SHALL show
code with syntax colours, line numbers and the finding's line marked; no page shows console text.

#### Scenario: Last run
- **WHEN** the user opens Last run
- **THEN** the overview shows as tables, without "Open as page"

### Requirement: Last run as tabs, wide tables and side panel
"Last run" SHALL show a tab "All categories" and one tab per rule category, each table as a data grid with the columns
the core made. "Full matrix" SHALL show one table per category with every rule as a column, scrolling sideways with
PR, title and author fixed; the command line keeps blocks of eight rule columns. A click on a cell SHALL list its
findings in a side panel.

#### Scenario: Full matrix with many rules
- **WHEN** a category has ten rules and the user turns on "Full matrix"
- **THEN** the category has one table with ten rule columns, not two blocks

#### Scenario: Cell of a rule
- **WHEN** the user clicks the cell of pull request 42 and rule API-001
- **THEN** the side panel shows "#42 · API-001" and only the findings of API-001 in that pull request

### Requirement: Measurement as a table
The rule detail SHALL show the newest measurement as a data grid from the core's result table, with its lines above
and below as text.

#### Scenario: Measured rule
- **WHEN** a measured rule is opened on the tab "Measurements"
- **THEN** the boxes per case and model are cells of a table, not aligned text
