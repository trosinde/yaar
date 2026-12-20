## ADDED Requirements

### Requirement: Automation without model access
Scheduled runs and polling SHALL start no review without model access and SHALL log the reason once per run. Their settings SHALL be
kept, and collecting the usage statistics SHALL go on.

#### Scenario: Scheduled time without access
- **WHEN** a scheduled time is reached without model access
- **THEN** no review starts, no error notification appears and the log says "no model access"
