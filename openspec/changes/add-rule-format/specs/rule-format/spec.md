## ADDED Requirements

### Requirement: Rule files
A rule SHALL be a folder containing `SKILL.md` that starts with YAML front matter between two lines `---`,
followed by the rule text in Markdown. Front matter fields `name` and `description` SHALL be non-empty strings.

#### Scenario: Valid minimal rule
- **WHEN** a folder holds a `SKILL.md` with `name`, `description` and `level`
- **THEN** the loader returns one rule with that name and no error

#### Scenario: Missing front matter
- **WHEN** `SKILL.md` does not start with a line `---`
- **THEN** the loader reports "missing front matter" with the file path and returns no rule for it

#### Scenario: Empty description
- **WHEN** `description` is missing or empty
- **THEN** the loader reports the file, the field `description` and "required, non-empty text"

### Requirement: Optional fields and defaults
The loader SHALL read `model`, `level`, `severity`, `status`, `sets` and `applies_to` and apply the defaults
`status: draft`, `severity: informational`, `model` from the configured `defaultModel`, empty `sets` and all
files for `applies_to`. Unknown fields SHALL be kept and ignored.

#### Scenario: Rule without status
- **WHEN** a rule has no `status`
- **THEN** its status is `draft`

#### Scenario: Unknown extra field
- **WHEN** a rule has a field `owner: team-a`
- **THEN** the rule loads without error and the field is ignored

### Requirement: Allowed values
`status` SHALL be one of `draft`, `observe`, `released`, `deprecated`; `severity` one of `action_required`,
`informational`; `level` one of the configured levels (default `L1`, `L2`, `L3`, `L4`). Any other value SHALL be
an error that names file, line, field and the allowed values.

#### Scenario: Unknown status
- **WHEN** a rule has `status: sharp`
- **THEN** the loader reports `status: unknown value 'sharp' (expected draft, observe, released, deprecated)`
  with file and line

#### Scenario: Custom levels
- **WHEN** `yade.json` defines the levels `A` and `B` and a rule has `level: L2`
- **THEN** the loader reports that `L2` is not one of `A`, `B`

### Requirement: All errors at once
The loader SHALL check every rule under the given path and report all errors together.

#### Scenario: Two broken rules
- **WHEN** a folder holds two rules, each with one error
- **THEN** both errors are reported in one run

### Requirement: Validate command
`yade rules validate <path>` SHALL list every valid rule with name, status, level and model, then all errors,
and exit with code 0 when there is no error and 1 otherwise.

#### Scenario: Demo rules
- **WHEN** the owner runs `yade rules validate demo/rules`
- **THEN** every demo rule is listed and the exit code is 0

#### Scenario: Invalid rules
- **WHEN** the owner runs `yade rules validate demo/invalid-rules`
- **THEN** every broken rule is reported and the exit code is 1

### Requirement: Schema for editors
The repository SHALL contain `schemas/rule.schema.json` describing the front matter, and every demo rule SHALL
validate against it.

#### Scenario: Schema matches demo rules
- **WHEN** the test suite validates `demo/rules/*/SKILL.md` front matter against the schema
- **THEN** no file fails
