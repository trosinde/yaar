## ADDED Requirements

### Requirement: Starting a review needs model access
Without model access the manager SHALL NOT show the actions that start a review ("Run review now", "Review selected", "Start review",
"Run again", reviewing new pull requests from the quality report). Open pull requests, findings that exist and their decisions
SHALL stay usable; "Measure … again now" SHALL NOT be shown.

#### Scenario: Existing findings
- **WHEN** a stored review has open findings and model access was removed
- **THEN** the user can go through them and post, reject or skip

#### Scenario: Open pull requests
- **WHEN** "Open pull requests" is shown without model access
- **THEN** the pull requests are listed and no review can be started
