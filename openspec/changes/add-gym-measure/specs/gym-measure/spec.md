## ADDED Requirements

### Requirement: Test cases in the rule repository
YADE SHALL read the test cases of a rule from `evaluation/expected-findings.md` in the rule repository. A case
SHALL be a bad case (`expect: finding`) or a good case (`expect: clean`), either as a dry run with synthetic files
in the file or as a reference to a pull request.

#### Scenario: Dry-run cases
- **WHEN** the file has a section `DEMO-001` with one bad and one good dry-run case
- **THEN** both cases are read with their files and expected file and line

#### Scenario: Pull request case
- **WHEN** a case names `repo`, `ref`, `base` and `head`
- **THEN** its change is the diff between `base` and `head` from the repository cache, and no code is written to
  the rule repository

#### Scenario: Broken case
- **WHEN** a case has no `expect`
- **THEN** the error names the file, the line and the case

### Requirement: Minimum cases
A rule SHALL have at least the minimum number of bad and good cases (default one each, `yade.json` may raise it).
Real pull requests SHALL NOT be required.

#### Scenario: Missing good case
- **WHEN** `DEMO-001` has one bad and no good case
- **THEN** measuring fails with `DEMO-001 needs at least 1 bad and 1 good case (found 1 bad, 0 good)`

#### Scenario: Dry run only
- **WHEN** a rule has only dry-run cases
- **THEN** it is measured and the result says `dry run only`

### Requirement: Measure and gate 1
`yade gym measure` SHALL run every case 5 times (or `--runs`) per model and SHALL pass gate 1 for a model when
every bad case is hit in at least 4 of 5 runs. It SHALL propose the cheapest model that passes.

#### Scenario: Defined model set
- **WHEN** `yade.json` has `gym.models` `[model-a, model-b]`, the rule has `model: model-c` and no `--models` is given
- **THEN** model-a, model-b and model-c are measured

#### Scenario: Models from the command line
- **WHEN** `--models model-b` is given
- **THEN** only model-b is measured, whatever `yade.json` says

#### Scenario: Unknown model
- **WHEN** a model of the set is not in the catalog
- **THEN** measuring stops before any call with `unknown model '<id>'; available: <ids>`

#### Scenario: Two models
- **WHEN** model A hits the bad case 5 of 5 times and model B 2 of 5 times
- **THEN** A passes gate 1, B fails, and A is proposed

#### Scenario: Cheapest passing model
- **WHEN** two models pass gate 1
- **THEN** the one with the lower estimated cost per run is proposed

#### Scenario: Good case
- **WHEN** a model reports a finding on a good case
- **THEN** that run is shown as a miss (false positive) and does not change gate 1

#### Scenario: Failed call
- **WHEN** the endpoint fails or returns no JSON in one run
- **THEN** that run counts as a miss and its message is listed

### Requirement: Result
The result SHALL be shown in the terminal with one box per run (filled = hit), percentage, gate, cost in USD and
time per model, and SHALL be written to `evaluation/results/<rule-id>/<timestamp>.json`.

#### Scenario: Result view
- **WHEN** the measurement ends
- **THEN** every model has one line with its boxes per case, percentage, gate 1, cost and time, followed by the
  proposal, and the exit code is 0 if a model passed gate 1, otherwise 1

#### Scenario: Demo
- **WHEN** `yade gym measure demo DEMO-001` runs against the fake endpoint
- **THEN** the view and the result file match the scripted answers
