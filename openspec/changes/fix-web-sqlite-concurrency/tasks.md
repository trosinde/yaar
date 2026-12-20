# Tasks: fix-web-sqlite-concurrency

## 1. Database
- [x] 1.1 `WebDb.ConnectionString` and `WebDb.PrepareAsync` with WAL (design D1, D2); `Program.cs` and `InitializeAsync` use them.
  Verify: `DatabaseConcurrencyTests.Prepare_switches_to_the_write_ahead_log`.
- [x] 1.2 Parallel test: 20 writers and 20 readers, all stored, time in the output (D3). Verify:
  `DatabaseConcurrencyTests.Twenty_decisions_at_once_are_all_stored`.
- [x] 1.3 Existing tests use the shared connection string. Verify: `SchemaUpgradeTests` green in CI.

## 2. Docs and records
- [x] 2.1 Manual chapter 16: backup with the container stopped, update order stop – back up – start (D4). Verify: docs check in
  CI, `ManualTests`.
- [x] 2.2 `docs/architecture.md` (data: WAL), decision 111, roadmap row 13q. Verify: docs check in CI.
- Docs: no screen changes, so no screenshots.

## Workflow follow-up
- After the merge: `/opsx:archive`.
