## ADDED Requirements

### Requirement: Pull requests of GitHub
YAAR SHALL review pull requests of `https://github.com/<owner>/<name>` like those of Azure DevOps: list, review, decide, post, withdraw. The
host stored with the project SHALL be asked; without one the address SHALL decide.

#### Scenario: Post on a changed line
- **WHEN** a finding on a changed line is posted
- **THEN** it is a review comment on this line

#### Scenario: Finding outside the changed lines
- **WHEN** a finding on an unchanged line is posted
- **THEN** it is a comment on the pull request that starts with file and line

#### Scenario: Posted already
- **WHEN** the same finding is posted from another computer
- **THEN** there is still one comment

### Requirement: Tokens stay with their host
A GitHub token SHALL be sent only to GitHub and an Azure DevOps token only to its server, by HTTP and by git. The GitHub Copilot sign-in SHALL
NOT be used to read repositories.

#### Scenario: Rules in Azure DevOps, code on GitHub
- **WHEN** a project has its rules in Azure DevOps and its code on GitHub
- **THEN** each server gets only its own token

### Requirement: Strangers start no automatic review
Automatic reviews SHALL take only pull requests of owners, members and collaborators of the repository.

#### Scenario: Pull request from a stranger
- **WHEN** somebody without a role in a public repository opens a pull request and the schedule runs
- **THEN** no model is asked; the pull request can still be reviewed by hand
