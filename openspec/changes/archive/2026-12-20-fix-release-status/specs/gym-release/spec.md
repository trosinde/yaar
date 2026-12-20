## ADDED Requirements

### Requirement: Release fields do not age a measurement
A measurement SHALL stay current when only status, model, level or severity of the rule changed after it.

#### Scenario: Observe, then released
- **WHEN** a rule was released as `observe` and is then released as `released` without a new measurement
- **THEN** the second release succeeds

#### Scenario: Rule text changed
- **WHEN** a sentence was added to the rule after the measurement
- **THEN** the release is refused with `measurement is older than <rule file>; measure again`

### Requirement: Demotion always works
`yaar gym release --status observe` SHALL set a `released` rule back to `observe` without measurement or gates.

#### Scenario: Released by mistake
- **WHEN** a `released` rule whose text changed after its measurement is released with `--status observe`
- **THEN** its status is `observe`, its model is unchanged and the commit is `Demote <id> to observe`
