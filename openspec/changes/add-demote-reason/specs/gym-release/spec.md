## ADDED Requirements

### Requirement: Reason for a step back
`yaar gym release` SHALL accept `--reason` when a rule goes back to `observe` or `draft` and SHALL put it into the commit message as one
line. It SHALL refuse a reason for a release.

#### Scenario: Back to draft with a reason
- **WHEN** a released rule is set back with `--status draft --reason "the model cannot see the callers"`
- **THEN** the commit is `Demote <id> to draft: the model cannot see the callers`
