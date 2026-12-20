## ADDED Requirements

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
