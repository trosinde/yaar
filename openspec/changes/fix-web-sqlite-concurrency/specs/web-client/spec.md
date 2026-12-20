## ADDED Requirements

### Requirement: Database for parallel use
The database of YAAR Web SHALL run in write-ahead-log mode, so reading never waits for a write, and every connection SHALL
wait up to 30 seconds for a busy database before it fails. Parallel decisions on findings SHALL all be stored.

#### Scenario: Write-ahead log after start
- **WHEN** YAAR Web has started on a new or an existing database
- **THEN** `PRAGMA journal_mode` answers `wal`

#### Scenario: Twenty decisions at once
- **WHEN** 20 decisions on findings are stored in parallel while 20 readers read the decisions
- **THEN** all 20 are stored, no reader or writer fails, and the test prints how long it took
