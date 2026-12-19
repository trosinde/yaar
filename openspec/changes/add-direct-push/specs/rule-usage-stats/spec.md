## ADDED Requirements

### Requirement: The manager collects after every review run
When a review run of the manager ends (by hand, scheduled or batch), the manager SHALL collect the usage records of
that project into the branch `yade-stats` of its rule repository, once per run. A failure SHALL NOT change the run's
result; the records SHALL stay in the outbox for the daily collection.

#### Scenario: Run over three pull requests
- **WHEN** a review run over three pull requests ends and the user may push to the rule repository
- **THEN** the branch `yade-stats` has three new record files from one push and the outbox is empty

#### Scenario: Offline
- **WHEN** a review run ends and the rule repository cannot be reached
- **THEN** the run is shown as done, its log has a warning that names the reason, and the records stay in the outbox

#### Scenario: Daily collection catches up
- **WHEN** records stayed in the outbox and the daily collection time is reached
- **THEN** the daily collection pushes them
