## ADDED Requirements

### Requirement: Git commands end
Every git command YAAR runs SHALL have a time limit: 30 minutes, or the minutes in `YAAR_GIT_TIMEOUT` (1 to 1440). At the limit
the command and its child processes SHALL be ended and the message SHALL name the command, the limit and the setting.

#### Scenario: Hanging fetch
- **WHEN** a fetch has run for 30 minutes
- **THEN** it is ended and the caller gets "git fetch … was ended after 30 minutes; YAAR_GIT_TIMEOUT sets another limit"
