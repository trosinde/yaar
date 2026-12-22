## ADDED Requirements

### Requirement: Links to rules and pull requests in YAAR Web
YAAR Web SHALL link every pull request number to its findings, and without findings to the pull request on its host marked with ↗. It SHALL link every
rule id to its page in Train for users who may open Train, and for others to the wiki page of the rule when there is one.

#### Scenario: Admin
- **WHEN** an admin of the project clicks a rule id in Reporting › Costs
- **THEN** the page of the rule opens

#### Scenario: Reviewer
- **WHEN** a reviewer sees a rule id and the project has no wiki
- **THEN** the id is plain text and no link leads to Train
