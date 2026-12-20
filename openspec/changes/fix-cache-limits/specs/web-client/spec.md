## ADDED Requirements

### Requirement: The server keeps only what it needs
YAAR Web SHALL clean the repository cache of every project once a day. Deleting a project SHALL stop its jobs and delete its files,
reviews and decisions. The clean-up SHALL NOT delete a folder that was not a deleted project's.

#### Scenario: Same name again
- **WHEN** a server admin deletes the project "demo" and creates a new project "demo"
- **THEN** the new project has no rules, reviews or decisions
