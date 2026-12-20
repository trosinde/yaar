## ADDED Requirements

### Requirement: Decisions survive several programs at once
The manager, the command line and scheduled runs MAY decide at the same time on one computer; every decision SHALL be kept. A decision
file that cannot be read as one SHALL be set aside as `<name>.damaged` and SHALL NOT be written over.

#### Scenario: Two at the same moment
- **WHEN** the manager and the command line each store a decision on pull request 42 at the same moment
- **THEN** both decisions are in the file

#### Scenario: Damaged file
- **WHEN** the decision file of pull request 42 ends in the middle and a new decision is stored
- **THEN** the old content is in `<name>.damaged` and the new decision is stored
