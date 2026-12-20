# gym-measure Specification

## Purpose

Measuring a rule in the gym: test cases in the rule repository, several runs per model, gate 1 and the cheapest model that passes. Introduced by `add-gym-measure`.

## Requirements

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

### Requirement: Live progress
`yade gym measure` SHALL print a start line with the number of calls and one line per finished model call with
progress, model, case, run, outcome, duration and estimated time left.

#### Scenario: Two runs of one model
- **WHEN** DEMO-001 is measured with `--models model-a --runs 2`
- **THEN** the output starts with `Measuring DEMO-001: 1 models × 3 cases × 2 runs = 6 calls`, has six lines from
  `[1/6]` to `[6/6]`, and the last one has no time left

### Requirement: Status of measurements
`yade gym status` SHALL list running measurements and those of the last day with progress, state and proposal.

#### Scenario: Finished measurement
- **WHEN** the measurement above has finished and `yade gym status` runs
- **THEN** it shows DEMO-001 with `6/6 (100%)`, state `finished` and proposal `model-a`

### Requirement: Limited parallel measurements
`yade gym measure` SHALL refuse to start, before any model call, when the configured number of measurements is already
running or the same rule is being measured.

#### Scenario: Limit reached
- **WHEN** two measurements are running and `--max-measurements 2` is given
- **THEN** the error names the running rules and no model is called

### Requirement: Show a measurement again
`yade gym show` SHALL print the last measurement of a rule as one table with one row per model and the columns model,
one per case, total, gate 1, cost in USD and mean time, without calling a model.

#### Scenario: Two models, one without price
- **WHEN** DEMO-001 was measured with model-a (priced) and gpt-4.1-mini (no price) and `gym show` runs
- **THEN** the row of model-a shows `■■`, `100 %`, `passed` and a cost, the row of gpt-4.1-mini shows `unknown`, and
  the last line is `Proposal: model-a`

#### Scenario: No measurement
- **WHEN** the rule was never measured
- **THEN** it says so and exits with 1

### Requirement: Earlier measurements
`yade gym show --list` SHALL list every measurement of the rule, newest first.

#### Scenario: Two measurements
- **WHEN** DEMO-001 was measured twice
- **THEN** the list has two lines, the first with date, `proposal model-a` and `model-a 100 %`

### Requirement: Cheapest model first
`yade gym measure` SHALL measure the models cheapest first and SHALL not measure more expensive models once one passed
gate 1 and gate 2, unless `--all` is given.

#### Scenario: Cheapest passes
- **WHEN** DEMO-001 is measured with model-a, model-b (cheaper) and a model without price, and model-b passes
- **THEN** only model-b is called (15 calls) and the others are shown as `not measured: cheaper model model-b passed`

### Requirement: Early stop
A model SHALL stop as soon as its result can no longer pass, and the result SHALL say why.

#### Scenario: Bad case missed
- **WHEN** model-a reports nothing on the bad case
- **THEN** its remaining cases are not run and the view shows `stopped early: '<case>' hit 0 of 5, gate 1 needs 4`

### Requirement: Runs that cannot reach the model
A run whose call cannot reach the model SHALL be retried when that may help and then be recorded as not run with its
cause; it SHALL count neither as hit nor as miss, and a model with such runs SHALL be neither proposed nor released.

#### Scenario: Temporary server error
- **WHEN** the endpoint answers 503 once and then a correct answer
- **THEN** the run counts with the answer and the model is complete

#### Scenario: Model not reachable
- **WHEN** every call of a bad case fails with 502
- **THEN** its runs are shown as `×` with the cause, the model is incomplete and there is no proposal

#### Scenario: No retry for a wrong key
- **WHEN** the endpoint answers 401
- **THEN** the call is made once

#### Scenario: Invalid answer
- **WHEN** the model answers without a JSON object
- **THEN** the run is a miss of the model

#### Scenario: Release of an incomplete measurement
- **WHEN** the newest measurement has runs that could not reach the chosen model
- **THEN** release is refused with "measurement incomplete"

### Requirement: Cases from reviews
The gym SHALL read the cases below `evaluation/feedback/` like those of `evaluation/expected-findings.md`. The same case from several
people SHALL count once. A new file SHALL make older measurements of its rule, and only of that rule, out of date.

#### Scenario: False positive measured
- **WHEN** a rule has a feedback file and is measured
- **THEN** the place is a good case: a finding there is a false positive

#### Scenario: Two people, one finding
- **WHEN** two people mark the same finding wrong with different comments
- **THEN** both files stay and the gym measures the case once
