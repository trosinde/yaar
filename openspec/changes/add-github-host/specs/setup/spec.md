## ADDED Requirements

### Requirement: Wizard for a GitHub project
The new project wizard SHALL have the steps "Repository", "Sign in", "Access check", "Blocking" and "Automatic reviews" for a GitHub
project. Steps "Blocking" and "Automatic reviews" SHALL appear only for GitHub projects. Nothing SHALL be saved before the access check
passes.

#### Scenario: Owner and name are enough
- **WHEN** the user types `acme-labs/weighing-service` after the fixed prefix `https://github.com/`
- **THEN** the wizard shows "✓ recognised · owner acme-labs · repository weighing-service" and the platform "GitHub"

#### Scenario: Server is preset
- **WHEN** step "Repository" is shown
- **THEN** the server reads `github.com` with "default", and "Change server" is disabled with the mark "Enterprise Server · later"

### Requirement: Sign in with a device code
Step "Sign in" SHALL show a device code, a button "Open GitHub in the browser", the rights YAAR asks for, and wait until the user approves.
After approval it SHALL show "✓ Signed in as @<login>". The sign-in SHALL be skipped when the computer is already signed in to the server.

#### Scenario: Approved
- **WHEN** the user enters the code on GitHub and approves YAAR
- **THEN** the step shows "✓ Signed in as @mkeller" and "Next: check access" is enabled

#### Scenario: Code expired
- **WHEN** the code expires before approval
- **THEN** the step shows "The code has expired. Get a new code." and nothing is stored

### Requirement: Access check before saving
Step "Access check" SHALL check the lines "Repository reachable", "Code readable", "Pull requests readable", "Reviews can be posted",
"Rule repository" and "Blocking has no effect yet". A failed line other than the last SHALL stop the save; the last line SHALL only warn.

#### Scenario: Branch without required approvals
- **WHEN** the target branch has no rule that requires an approved review
- **THEN** the step warns "YAAR can request changes, but GitHub will still let anyone merge." and the user can go on

### Requirement: Blocking dialog
Step "Blocking" and the project settings of a GitHub project SHALL show one switch per severity `critical`, `major`, `minor` with a
preview of an example review that reads "Changes requested" or "Commented". Default: `critical` and `major` on.

#### Scenario: Minor switched on
- **WHEN** the user switches `minor` on
- **THEN** the preview of the example review with three `minor` findings reads "Changes requested"

### Requirement: Who is reviewed automatically
Step "Automatic reviews" SHALL show which authors of the open pull requests are reviewed automatically and which wait for the user, with
their permission on the repository.

#### Scenario: Two waiting
- **WHEN** two open pull requests come from authors without write access
- **THEN** the step lists them under "Waits for you" with "2 open PRs"
