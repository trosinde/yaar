# gym-release Specification

## Purpose

Releasing a rule from the gym: gate 2, level and severity against the definitions, and the release commit as observe or released. Introduced by `add-gym-release`.

## Requirements

### Requirement: Gate 2
A rule SHALL only be released with a model that passed gate 1 and had no finding on any good case in the latest
measurement.

#### Scenario: Release refused at 3 of 5
- **WHEN** the chosen model hit the bad case in 3 of 5 runs
- **THEN** release fails with `gate 1 failed: '<case>' hit 3 of 5 (needs 4)` and the rule file is unchanged

#### Scenario: False positive
- **WHEN** the chosen model reported a finding on a good case in any run
- **THEN** release fails with `gate 2 failed: '<case>' had a finding in <n> of 5 runs`

#### Scenario: No measurement
- **WHEN** the rule has no result file
- **THEN** release fails with `no measurement for <id>; run yade gym measure first`

### Requirement: Classification proposal
`yade gym classify` SHALL propose a configured level and severity with a one-sentence reason and the similar released
rules it compared with.

#### Scenario: Proposal
- **WHEN** `yade gym classify demo DEMO-001` runs against the fake endpoint
- **THEN** it prints the proposal, the current values, the reason and the similar rules

#### Scenario: Unknown level in the answer
- **WHEN** the model proposes a level that is not configured
- **THEN** the command fails and names the configured levels

### Requirement: Release
`yade gym release` SHALL write status, model, level and severity into the rule file, keep every other byte, and commit
the rule file and the result file in the rule repository unless `--no-commit` is given.

#### Scenario: Release as observe
- **WHEN** a rule passed both gates and `yade gym release <root> DEMO-001 --status observe` runs
- **THEN** the rule file has `status: observe` and the proposed model, and one commit contains the rule file and the
  result file

#### Scenario: Other staged changes
- **WHEN** other changes are staged in the rule repository
- **THEN** release fails with `other changes are staged` and nothing is written

### Requirement: Add a case
`yade gym add-case` SHALL append a dry-run case to `evaluation/expected-findings.md`.

#### Scenario: False positive as good case
- **WHEN** `yade gym add-case <root> DEMO-001 --name "good: retry" --expect clean --file src/Retry.cs --from retry.cs` runs
- **THEN** the file has a new case `good: retry` under `DEMO-001` that the parser reads without error

### Requirement: Release fields do not age a measurement
A measurement SHALL stay current when only status, model, level or severity of the rule changed after it.

#### Scenario: Observe, then released
- **WHEN** a rule was released as `observe` and is then released as `released` without a new measurement
- **THEN** the second release succeeds

#### Scenario: Rule text changed
- **WHEN** a sentence was added to the rule after the measurement
- **THEN** the release is refused with `measurement is older than <rule file>; measure again`

### Requirement: Demotion always works
`yade gym release --status observe` SHALL set a `released` rule back to `observe` without measurement or gates.

#### Scenario: Released by mistake
- **WHEN** a `released` rule whose text changed after its measurement is released with `--status observe`
- **THEN** its status is `observe`, its model is unchanged and the commit is `Demote <id> to observe`
