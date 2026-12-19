## ADDED Requirements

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
