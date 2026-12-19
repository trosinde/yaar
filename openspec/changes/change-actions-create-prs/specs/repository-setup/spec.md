## MODIFIED Requirements

### Requirement: Actions settings match the template

The setup script SHALL set GitHub Actions to: enabled, all actions allowed, SHA pinning not required,
default workflow token permission `read`, workflows allowed to create and approve pull requests (for the screenshot
pull request of the workflow "Screenshots"), and approval required for fork pull request runs of first-time
contributors.

#### Scenario: Actions settings after setup

- **WHEN** the setup script has run
- **THEN** `actions/permissions` returns `enabled: true`, `allowed_actions: all`,
  `sha_pinning_required: false`
- **AND** `actions/permissions/workflow` returns `default_workflow_permissions: read` and
  `can_approve_pull_request_reviews: true`
- **AND** `actions/permissions/fork-pr-contributor-approval` returns
  `approval_policy: first_time_contributors`
