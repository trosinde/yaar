## ADDED Requirements

### Requirement: Back to draft
`yaar gym release --status draft` SHALL set an `observe` or `released` rule back to `draft` without measurement or gates and SHALL change
nothing else unless level or severity is given. It SHALL refuse a rule with another status.

#### Scenario: Released rule
- **WHEN** a `released` rule is set back with `--status draft --no-commit`
- **THEN** its status is `draft`, its model is unchanged and nothing is committed

#### Scenario: Already a draft
- **WHEN** the rule is a draft
- **THEN** the command fails and says there is nothing to take back
