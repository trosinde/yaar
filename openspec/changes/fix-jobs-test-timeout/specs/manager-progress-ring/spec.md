## ADDED Requirements

### Requirement: Ring tests do not depend on time
The tests of the ring SHALL hold their jobs until the test releases them, without a timeout, so the result does not depend on how fast the runner starts a job.

#### Scenario: Slow runner
- **WHEN** the second job of the ring test starts late on a busy runner
- **THEN** the first job is still running and the ring shows "2 running"
