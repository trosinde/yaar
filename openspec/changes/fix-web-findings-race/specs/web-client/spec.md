## ADDED Requirements

### Requirement: Pages read the database on one thread per context
Work a page moves to another thread SHALL use a database context of its own.

#### Scenario: Findings while the frame loads
- **WHEN** the page Findings reads the decisions while its frame reads the projects
- **THEN** both get their data
