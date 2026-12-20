## ADDED Requirements

### Requirement: Jobs can be stopped
"Jobs" SHALL offer "Stop" for a job that waits or runs, only to admins of its project, and the server SHALL refuse it for anybody else. A
stopped job SHALL show who stopped it, and the same pull request SHALL be startable again at once.

#### Scenario: Server does not answer
- **WHEN** a review waits for a git server that does not answer and an admin clicks "Stop"
- **THEN** the job ends as "stopped by <admin>" and the next job starts
