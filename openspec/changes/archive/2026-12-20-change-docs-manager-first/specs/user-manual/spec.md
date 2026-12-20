## ADDED Requirements

### Requirement: Manager first
The README and the user manual SHALL describe the YADE Manager first: every task a user does in the manager is
explained with the manager's pages and buttons. The command line and the skills of the AI assistant SHALL stay
documented in a chapter of their own and in the reference.

#### Scenario: A task with a page in the manager
- **WHEN** a chapter explains a task that the manager has a page for (for example measuring a rule)
- **THEN** it explains the page first and names the command only as an alternative

#### Scenario: Internals
- **WHEN** a text explains how YADE works inside (layers, files, how a review is made)
- **THEN** it is in `docs/architecture.md` or another technical document, not in the manual

### Requirement: Screenshots of the real views
The pictures of the manager in the README and the manual SHALL be rendered from the real WPF views by
`tools/Screenshots` with synthetic data only, and the workflow `screenshots.yml` SHALL render them on a Windows runner
for pull requests that change the manager.

#### Scenario: Pull request changes the manager
- **WHEN** a pull request changes `src/Yade.Manager*`, `tools/Screenshots` or `demo`
- **THEN** the workflow uploads the pictures as artifact `screenshots`

#### Scenario: Committed by hand
- **WHEN** the owner starts the workflow by hand with "commit" on a branch other than `main`
- **THEN** changed pictures are committed to that branch

#### Scenario: Release
- **WHEN** a version is released
- **THEN** the manual PDF contains the pictures
