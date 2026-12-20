## ADDED Requirements

### Requirement: YAAR Web takes part
YAAR Web SHALL put its decisions on the branch `yaar-stats` in the format of the manager and SHALL count the decisions of the team like its own. It
SHALL do so in the background; a decision SHALL count on the server at once. `triage.shared: false` SHALL keep them on the server.

#### Scenario: Wrong in the browser
- **WHEN** vera marks a finding as wrong in YAAR Web and somebody opens the pull request in the manager two minutes later
- **THEN** the manager shows "wrong · vera"

#### Scenario: Skipped in the manager
- **WHEN** somebody skipped a finding in the manager and an admin opens the findings in YAAR Web for the second time
- **THEN** the finding is shown as skipped with the name

#### Scenario: No right to push
- **WHEN** the technical user may not push `yaar-stats`
- **THEN** the decision counts on the server and the page Findings names the reason
