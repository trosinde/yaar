## ADDED Requirements

### Requirement: Pull requests of GitHub
YAAR SHALL list, review and decide on pull requests of a GitHub repository like those of Azure DevOps. The project SHALL store its
platform and, for GitHub, the server address, `https://github.com` by default.

#### Scenario: Project on github.com
- **WHEN** a project has the address `https://github.com/acme-labs/weighing-service`
- **THEN** its open pull requests into the target branch are listed and can be reviewed

### Requirement: One review per sending
YAAR SHALL send all confirmed findings of a pull request as one GitHub review, one comment per finding on its line, each starting with
severity and level and linking its rule. A finding already in the pull request SHALL NOT be sent again.

#### Scenario: Three confirmed findings
- **WHEN** the user sends three confirmed findings of one pull request
- **THEN** GitHub shows one review with three line comments

#### Scenario: Sent before
- **WHEN** a finding is sent that the pull request already holds
- **THEN** it is left out of the review

### Requirement: Blocking per severity
A review SHALL request changes when it holds at least one finding whose severity the project marks as blocking, and SHALL comment
otherwise. `critical` and `major` SHALL block by default.

#### Scenario: Critical finding
- **WHEN** a review with one `critical` and two `minor` findings is sent with the default setting
- **THEN** the review requests changes

#### Scenario: Only minor findings
- **WHEN** a review with only `minor` findings is sent with the default setting
- **THEN** the review comments

#### Scenario: Own pull request
- **WHEN** the signed-in person sends a blocking review on their own pull request
- **THEN** the review is sent as a comment and YAAR shows "Sent as a comment: GitHub does not allow you to block your own pull request."

### Requirement: Findings only for the change
YAAR SHALL report only findings caused by the change. A finding about a place outside the changed lines SHALL be placed on the
changed line that causes it and SHALL name the affected file and line. A finding without a causing changed line SHALL be dropped.

#### Scenario: Caller broken outside the change
- **WHEN** a changed signature in `TareService.cs` line 57 breaks a caller in `GatewayClient.cs` line 88
- **THEN** the comment sits on `TareService.cs` line 57 and names `GatewayClient.cs:88`

#### Scenario: Old violation in untouched code
- **WHEN** the model sees a violation in a file the pull request does not touch
- **THEN** no finding is reported

### Requirement: Automatic reviews only for authors with write access
Scheduled reviews SHALL take only pull requests whose author has `admin`, `maintain` or `write` permission on the repository. All other
pull requests SHALL be shown as "waits for you" and SHALL be reviewed only when the user starts them.

#### Scenario: Pull request from a fork
- **WHEN** a person without write access opens a pull request from a fork and the schedule runs
- **THEN** no model is asked, and the pull request list shows "waits for you" and "Review now"

### Requirement: Token stays with its server
The GitHub token SHALL be sent only to the stored GitHub server, by HTTP and by git. The GitHub Copilot sign-in SHALL NOT be used to read
repositories.

#### Scenario: Rules in Azure DevOps, code on GitHub
- **WHEN** a project has its rules in Azure DevOps and its code on GitHub
- **THEN** each server gets only its own token
