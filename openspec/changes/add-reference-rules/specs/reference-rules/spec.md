## ADDED Requirements

### Requirement: Reference set
The repository SHALL hold a set of synthetic rules with bad and good cases under `demo/reference/` that shows whether the rule system works.

#### Scenario: Complete
- **WHEN** a rule of the set has no bad case, no good case or no expected view
- **THEN** a test fails and names the rule

### Requirement: Expected view of every case
Every pull request to YAAR SHALL be checked, without a model, for what the model gets in each case of the set.

#### Scenario: Diff shows more than before
- **WHEN** a change of YAAR puts lines into the diff that a case lists as not in the diff
- **THEN** a test fails and names the case and the line

#### Scenario: File no longer readable
- **WHEN** `read_file` does not return a file that a case lists as readable
- **THEN** a test fails and names the case and the file

### Requirement: Baseline with real models
A person SHALL be able to measure the set with real models and compare the result with the stored baseline.

#### Scenario: Rule got worse
- **WHEN** a rule passed gate 1 or gate 2 in the baseline and fails now with the same model
- **THEN** the script names the rule, the model and the gate and ends with exit code 1

#### Scenario: Baseline out of date in a pull request
- **WHEN** prompt version, rules or cases are newer than the baseline
- **THEN** CI shows a warning and the pull request can be merged

#### Scenario: Baseline out of date in a release
- **WHEN** a release starts while an existing baseline is out of date
- **THEN** the release stops and says how to measure again
