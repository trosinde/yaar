# pipeline-check Specification

## Purpose

The pull request check in the Azure DevOps pipeline: released rules only, comments once, exit code as gate (decision 57). Introduced by `add-pipeline`.

## Requirements

### Requirement: Pull request check in the pipeline
`yaar review pipeline` SHALL run only the released rules on the pull request, save the review, post every finding not
commented yet and return exit code 2 when a finding is at or above `--fail-on` (default major), 1 when it could not
check any released rule, else 0.

#### Scenario: Major finding
- **WHEN** a released rule finds a major problem and `--fail-on` is major
- **THEN** the finding is posted, an error issue is logged and the exit code is 2

#### Scenario: Second push
- **WHEN** the check runs again and the finding is already commented at the same file and line
- **THEN** no second comment is posted

### Requirement: Build variables and sign-in
In a build the command SHALL take the repository and the pull request from `BUILD_REPOSITORY_URI` and
`SYSTEM_PULLREQUEST_PULLREQUESTID` when they are not given, and sign in with `SYSTEM_ACCESSTOKEN` as bearer token when
`YAAR_AZDO_TOKEN` is not set.

#### Scenario: Build identity
- **WHEN** only `SYSTEM_ACCESSTOKEN` is set
- **THEN** every Azure DevOps request carries `Authorization: Bearer <token>`
