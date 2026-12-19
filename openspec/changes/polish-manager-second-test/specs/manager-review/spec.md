## ADDED Requirements

### Requirement: Pull request link at the finding
The findings page SHALL show next to each finding a button with the number of its pull request that opens it in Azure
DevOps at the file of the finding, also with the key O.

#### Scenario: Finding in a file
- **WHEN** the user presses O on a finding of pull request 42 in `src/Demo/OrderWorker.cs`
- **THEN** the browser opens pull request 42 on its changed files at `/src/Demo/OrderWorker.cs`

#### Scenario: Finding without a file
- **WHEN** the finding names no file
- **THEN** the browser opens the pull request itself
