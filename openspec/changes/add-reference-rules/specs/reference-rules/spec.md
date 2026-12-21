## ADDED Requirements

### Requirement: Reference set
The repository SHALL hold a set of synthetic rules under `demo/reference/`, each with at least one pull request case.

#### Scenario: Rule without a case
- **WHEN** a rule of the set has no case
- **THEN** a test fails

### Requirement: Context of every case
Every build SHALL check for each case of the set, without a real model, what a review gives the model.

#### Scenario: Text missing in the diff
- **WHEN** the diff does not hold a text the case expects
- **THEN** the build fails and names the case and the text

#### Scenario: Diff shows too much
- **WHEN** the diff holds a text the case lists as not in the diff
- **THEN** the build fails and names the case and the text

#### Scenario: File not readable
- **WHEN** `read_file` does not return the expected content of a file
- **THEN** the build fails and names the case and the path

#### Scenario: Rule incomplete in the prompt
- **WHEN** a section of the rule does not reach the model
- **THEN** the build fails and names the section
