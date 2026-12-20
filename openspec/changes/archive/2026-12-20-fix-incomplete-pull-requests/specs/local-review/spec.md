## ADDED Requirements

### Requirement: Incomplete pull requests
YAAR SHALL accept pull requests from Azure DevOps that lack optional fields and SHALL name the pull request and the
field when a required one is missing.

#### Scenario: Merge commit missing in the list
- **WHEN** an active pull request has no `lastMergeTargetCommit` and no `repository.remoteUrl`
- **THEN** the list contains it with an empty target commit and the repository URL of the project as clone URL

#### Scenario: Required field missing
- **WHEN** a pull request has no `targetRefName`
- **THEN** the error names the pull request id and `targetRefName`

#### Scenario: Review without merge commits
- **WHEN** `yaar review run` is started for a pull request without merge commits
- **THEN** it stops before cloning and says the merge is not computed yet

### Requirement: Access check independent of pull requests
The project dialogue SHALL accept a repository URL when its branches can be read, even if the pull request list fails.

#### Scenario: Pull request list fails
- **WHEN** branches are read but the pull request list fails
- **THEN** the URL is accepted and a note with the reason is printed
