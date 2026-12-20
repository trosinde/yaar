## MODIFIED Requirements

### Requirement: Reviews run in the container
Reviews SHALL run in a queue of the server, independent of the browser: one after the other in each project, up to three projects at the same
time. "Jobs" SHALL show each review with who or what started it, its state and its step. Waiting jobs SHALL go on after a restart of the server;
a job the server was killed in SHALL be shown as failed and SHALL NOT start again by itself.

#### Scenario: Browser closed
- **WHEN** an admin starts a review and closes the browser
- **THEN** the review finishes and its findings are there at the next visit

#### Scenario: One project hangs
- **WHEN** the git server of project A does not answer during a review
- **THEN** a review of project B starts and finishes

#### Scenario: Restart
- **WHEN** the container restarts while two reviews wait
- **THEN** both run after the start

## ADDED Requirements

### Requirement: Train opens without asking the rule repository
Train SHALL show the rules the server has, the state against the branch and when YAAR looked. Asking the repository SHALL be a job, at most every
five minutes; the first clone too.

#### Scenario: Repository does not answer
- **WHEN** an admin opens Train and the rule repository does not answer
- **THEN** the page shows the rules at once and the job fails later with the reason
