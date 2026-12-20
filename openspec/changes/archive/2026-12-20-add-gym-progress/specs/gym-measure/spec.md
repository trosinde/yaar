## ADDED Requirements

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
