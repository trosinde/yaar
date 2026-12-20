## ADDED Requirements

### Requirement: Screenshots wait openly for an approval
When GitHub holds the checks of the screenshot pull request, the workflow "Screenshots" SHALL end with a warning that names the pull request and the next step. It SHALL NOT approve its own checks or bypass the branch protection.

#### Scenario: Owner's token is stored
- **WHEN** the secret `SCREENSHOTS_TOKEN` exists and changed pictures were rendered on `main`
- **THEN** the checks of the pull request start by themselves and the workflow merges it when they are green

#### Scenario: No token
- **WHEN** the secret is missing
- **THEN** the job is green with the warning "Screenshots wait for the owner", and the pull request stays open
