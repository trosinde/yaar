# manager-progress-ring Specification

## Purpose

The ring for running jobs in the manager window, with the share done and a click into the jobs list (decision 55). Introduced by `add-manager-progress-ring`.

## Requirements

### Requirement: Ring for running jobs
The window SHALL show one ring for all running jobs in the header of every page, filled by the part done when every
running job knows it and spinning otherwise, with "<n> running · <percent> %" next to it. It SHALL appear only when a
job runs longer than one second, keep its place and size, and open the jobs list on click.

#### Scenario: Review with known amount
- **WHEN** a review of two pull requests has finished the first and 3 of 6 rules of the second
- **THEN** the ring is filled to 75 % and the text says "1 running · 75 %"

#### Scenario: Job without amount
- **WHEN** only a sync of the rules runs
- **THEN** the ring spins and the text says "1 running"

### Requirement: Amount done per job
Review runs, automatic runs, measurements and the update SHALL report the part done; the jobs list SHALL show a bar
per job, filled for those with an amount.

#### Scenario: Measurement
- **WHEN** a measurement has made 12 of 40 calls
- **THEN** its job is at 30 %

### Requirement: Bars on the pages
"Run review" and the measurement card of the gym SHALL show a filled bar with the part done while they run.

#### Scenario: Run review
- **WHEN** a run is at 50 %
- **THEN** the bar on "Run review" is half filled and the step text is shown below it

### Requirement: Ring tests do not depend on time
The tests of the ring SHALL hold their jobs until the test releases them, without a timeout, so the result does not depend on how fast the runner starts a job.

#### Scenario: Slow runner
- **WHEN** the second job of the ring test starts late on a busy runner
- **THEN** the first job is still running and the ring shows "2 running"
