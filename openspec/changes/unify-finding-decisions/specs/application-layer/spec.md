## ADDED Requirements

### Requirement: One workflow for decisions on findings
Post, wrong, skip and change SHALL be one workflow of `Yaar.Application` for manager, YAAR Web and command line. Clients SHALL
differ only in where a decision is kept. A test SHALL fail when a client matches decisions to findings, withdraws comments or
writes decisions itself.

#### Scenario: Second workflow in a client
- **WHEN** a client calls `TriageMatch.Assign` or writes the decision file
- **THEN** `ArchitectureTests` fails and names file and line
