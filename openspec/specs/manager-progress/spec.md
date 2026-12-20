# manager-progress Specification

## Purpose

The jobs list of the manager: every long task with its steps, errors and a way to stop it. Introduced by `add-manager-progress`.

## Requirements

### Requirement: Jobs list
The window SHALL show "<n> running" and "<n> failed" when there are such jobs and open, on click, a list of the jobs
with name, start time, current step and error, "Stop" for running jobs that can stop, and "Clear done". A job that
fails after the user left its page SHALL stay in the list with its error.

#### Scenario: Failed job stays visible
- **WHEN** a sync of the rules fails while the user is on another page
- **THEN** the sidebar shows "1 failed" and the list shows the job with its error until "Clear done"

### Requirement: Steps of long jobs
Long jobs SHALL show their current step in the jobs list: a review the pull request and either "fetching the
repository" or "<done> of <total> rules"; a measurement calls done, calls in total and time left; a release
"committing" and "pushing"; the update the download percentage; the model check "waiting for the sign-in".

#### Scenario: Review step
- **WHEN** a review of pull request 12 has finished 3 of 9 rules
- **THEN** the job's step is "#12 · 3 of 9 rules" and the run page shows the same text

### Requirement: Stop inside a pull request
Stopping a review run SHALL cancel the model calls of the pull request under review; reviews saved before stay, the
current one is not saved.

#### Scenario: Stop during the first pull request
- **WHEN** the user stops a run of two pull requests while the first one is under review
- **THEN** the run ends as stopped, nothing is saved for the first and the second is not reviewed

### Requirement: OpenCode start in the background
"Improve in OpenCode" and "Add cases" SHALL look for OpenCode off the UI thread; the window stays usable meanwhile.

#### Scenario: Slow search
- **WHEN** finding OpenCode takes a second
- **THEN** the window answers clicks meanwhile and the message follows when OpenCode is started

### Requirement: Long reads run as jobs
A page whose data is fetched from a repository or asked from Azure DevOps for many pull requests (costs, quality report,
review coverage, comment threads, scan for new rules) SHALL load it as a job: ring, jobs list with the current step, the
error when it fails, and a link back to the page.

#### Scenario: Costs for the first time
- **WHEN** the user opens Costs and the rule repository has to be read
- **THEN** the jobs list shows "Read costs of demo" with its step and "Stop", and other pages can be used meanwhile

#### Scenario: Coming back
- **WHEN** the user leaves Costs while the job runs and opens Costs again
- **THEN** the same page is shown and no second job starts

#### Scenario: Data read a moment ago
- **WHEN** Costs is opened again within five minutes
- **THEN** it shows at once without a job
