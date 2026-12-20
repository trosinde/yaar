## MODIFIED Requirements

### Requirement: Recording is optional and never breaks a review
Every review SHALL record the cost of its model calls. Single-rule runs SHALL write a record of kind `rule-test` that
the usage statistics ignore. When the rule repository switches statistics off, the record SHALL hold models, tokens
and cost but no outcome per rule. Each entry SHALL keep the status the rule had when it ran. A failure to record SHALL
NOT change the review result.

#### Scenario: Recording cannot fail the review
- **WHEN** the record cannot be written (for example the outbox folder is not writable)
- **THEN** the review result is the same as without recording and a warning names the folder

#### Scenario: Single-rule runs are not recorded
- **WHEN** a review runs with `--rule <id>`
- **THEN** no usage per rule is recorded; a record of kind `rule-test` is written that only the cost overview counts

#### Scenario: Rule folder without a remote
- **WHEN** the rule folder has no remote `origin`
- **THEN** the record stays in the local outbox, the cost overview of this computer counts it as
  `of this computer only`, and the review prints
  `Usage statistics: not collected, the rule folder has no remote 'origin'; costs are counted on this computer only.`

#### Scenario: Switched off in the rule repository
- **WHEN** the rule repository's `yade.json` has `"stats": { "enabled": false }`
- **THEN** reviews write records with models, tokens and cost only, and the usage per rule shows nothing for them

#### Scenario: Status at run time
- **WHEN** rule DEMO-002 ran as `observe` and was released afterwards
- **THEN** its earlier entries keep `observe`, and records written before this change take the current status
