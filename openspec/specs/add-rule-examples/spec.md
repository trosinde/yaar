# add-rule-examples Specification

## Purpose

Synthetic bad and good examples with code inside each rule, written from its gym cases (decision 44). Introduced by `add-rule-examples`.

## Requirements

### Requirement: Examples in the rule
YAAR SHALL write the section `## Examples` of a rule from its first synthetic bad and good case with code, and SHALL
keep the section out of the model prompt and out of the rule fingerprint.

#### Scenario: Examples written
- **WHEN** `yaar rules examples` runs for a rule with a synthetic bad and good case
- **THEN** the rule file holds `### Bad: …` and `### Good: …` with the case files as code blocks, and a second run
  changes nothing

#### Scenario: Measurement stays valid
- **WHEN** only the examples of a measured rule are written
- **THEN** the rule fingerprint is unchanged and the measurement can still be released

#### Scenario: Missing case
- **WHEN** a rule has no synthetic bad or good case with code
- **THEN** the command names the rule and what is missing and leaves the file unchanged

### Requirement: Released rules have examples
`yaar gym release --status released` SHALL refuse a rule without a synthetic bad and good case and SHALL restore the
rule file when the release fails.

#### Scenario: Release without a good case
- **WHEN** a rule with only a bad synthetic case is released as `released`
- **THEN** the release stops with a message that names the missing good case and the rule file is unchanged
