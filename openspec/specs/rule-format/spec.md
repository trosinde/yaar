# rule-format Specification

## Purpose

The rule format: one Markdown file per rule with front matter, its schema, the loader and `yaar rules validate`. Introduced by `add-rule-format`.

## Requirements

### Requirement: Rule files
A rule SHALL be a Markdown file `rules/<category>/<name>.md` that starts with YAML front matter between two
lines `---`, followed by the rule text. The loader SHALL read every `.md` file below `rules/` of the given root
and nothing else.

#### Scenario: Valid rule
- **WHEN** `rules/code/no-silent-catch.md` has all required fields and sections
- **THEN** the loader returns one rule with its `id` and category `code` and no error

#### Scenario: Missing front matter
- **WHEN** a rule file does not start with a line `---`
- **THEN** the loader reports "missing front matter" with the file path and returns no rule for it

#### Scenario: Files outside rules
- **WHEN** the root holds `templates/rule.md` and `evaluation/expected-findings.md`
- **THEN** neither is read as a rule

### Requirement: Required front matter
Front matter SHALL contain `id`, `title`, `enabled`, `level`, `severity`, `tags` and `sources`. `id` SHALL
match `<CATEGORY>-<NNN>` and be unique under the root. `severity` SHALL be `critical`, `major` or `minor`.
`level` SHALL be one of the configured levels (default `L1`, `L2`, `L3`, `L4`).

#### Scenario: Unknown severity
- **WHEN** a rule has `severity: high`
- **THEN** the loader reports `severity: unknown value 'high' (expected critical, major, minor)` with file and
  line

#### Scenario: Duplicate id
- **WHEN** two rules have `id: API-001`
- **THEN** the loader reports the duplicate with both file paths

#### Scenario: Custom levels
- **WHEN** `yaar.json` defines the levels `A` and `B` and a rule has `level: L2`
- **THEN** the loader reports that `L2` is not one of `A`, `B`

### Requirement: Required body
The body SHALL start with `# <title>` equal to `title` and contain the sections `## Objective`,
`## Instructions`, `## Pass when`, `## Fail when` and `## Finding`. `## Do not flag` and `## Context` are
optional. Other sections SHALL be kept and ignored.

#### Scenario: Missing section
- **WHEN** a rule has no `## Fail when`
- **THEN** the loader reports the file and "missing section 'Fail when'"

### Requirement: YAAR fields and defaults
The loader SHALL read the optional fields `applies_to`, `model`, `status` and `sets`. A missing `status` SHALL
be `draft`. A missing `model` SHALL be the configured `defaultModel`, and an error when none is configured.
Unknown fields SHALL be kept and ignored. `enabled: false` with `status` `observe` or `released` SHALL be an
error.

#### Scenario: Rule without status
- **WHEN** a rule has `enabled: true` and no `status`
- **THEN** its status is `draft`

#### Scenario: Contradiction
- **WHEN** a rule has `enabled: false` and `status: released`
- **THEN** the loader reports the contradiction with file and line

#### Scenario: Unknown status
- **WHEN** a rule has `status: sharp`
- **THEN** the loader reports `status: unknown value 'sharp' (expected draft, observe, released, deprecated)`

### Requirement: All errors at once
The loader SHALL check every rule under the root and report all errors together.

#### Scenario: Two broken rules
- **WHEN** two rules each have one error
- **THEN** both errors are reported in one run

### Requirement: Validate command
`yaar rules validate <root>` SHALL list every valid rule with id, status, level, severity and model, then all
errors, and exit with code 0 when there is no error and 1 otherwise.

#### Scenario: Demo rules
- **WHEN** the owner runs `yaar rules validate demo`
- **THEN** every demo rule is listed and the exit code is 0

#### Scenario: Invalid rules
- **WHEN** the owner runs `yaar rules validate demo/invalid`
- **THEN** every broken rule is reported and the exit code is 1

### Requirement: Schema for editors
The repository SHALL contain `schemas/rule.schema.json` describing the front matter, and every demo rule SHALL
validate against it.

#### Scenario: Schema matches demo rules
- **WHEN** the test suite validates the front matter of `demo/rules/**/*.md` against the schema
- **THEN** no file fails
