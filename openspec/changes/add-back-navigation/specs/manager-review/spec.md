## ADDED Requirements

### Requirement: Findings keep the entry they were opened from
Findings opened from "Open pull requests" SHALL keep that entry marked in the side bar; findings opened from any other page SHALL mark "Last run".

#### Scenario: From the list
- **WHEN** the user opens the findings of a pull request from "Open pull requests"
- **THEN** "Open pull requests" is marked, not "Last run"

#### Scenario: From To do
- **WHEN** the user chooses "Go through 4 findings" on "To do"
- **THEN** the area Review is shown with "Last run" marked
