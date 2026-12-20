## ADDED Requirements

### Requirement: Merged changes are archived
A change SHALL be archived with `/opsx:archive` once its pull request is merged; checks that only the owner can do SHALL be listed
in `docs/plan/owner-checks.md` instead of keeping the change open.

#### Scenario: Owner check left
- **WHEN** a merged change still has the task "Owner: install and update on Windows"
- **THEN** the change is archived and the task stands in `docs/plan/owner-checks.md` as open
