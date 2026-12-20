## ADDED Requirements

### Requirement: Setup recognises GitHub
Guided project setup, the project form of the manager and the project settings of YAAR Web SHALL offer the choice between Azure DevOps and GitHub, set from the address, SHALL ask for a
GitHub token when none is stored, SHALL name the rights it needs and SHALL test the access before saving.

#### Scenario: First GitHub project
- **WHEN** somebody enters a GitHub address and no token is stored
- **THEN** YAAR asks for the token, names "Contents: read" and "Pull requests: read and write", and shows the default branch and the number of open pull requests

#### Scenario: Token without the right
- **WHEN** the token may not read pull requests
- **THEN** the message names the missing right and nothing is saved
