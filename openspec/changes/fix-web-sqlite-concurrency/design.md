# Design: fix-web-sqlite-concurrency

## Context
`Program.cs` registers `WebDb` with `UseSqlite($"Data Source={paths.Database}")`; tests build the same string by hand. The
database holds accounts, roles, projects, memberships, jobs, decisions and the log; files of reviews and rules are not in it.
Pages, `ReviewJobs`, `DecisionSharing`, the scheduler, the webhook and `reset-admin` (`docker exec`, a second process) open it.

## Decisions
- **D1 WAL, set at start.** `WebDb.PrepareAsync` runs `EnsureCreated`, the schema upgrade and `PRAGMA journal_mode=WAL`;
  `InitializeAsync` calls it. The mode is stored in the database file, so every later connection – also of `reset-admin` –
  uses it. Synchronous stays at its default (FULL): no lost transaction on a power cut, the cost is small at this write volume.
  Alternative "Postgres now" rejected: one container, little writing; it stays with worker separation (phase 5).
- **D2 One connection string.** `WebDb.ConnectionString(path)` with `DefaultTimeout = 30` (the driver retries a busy
  database until then) and pooling on; `Program.cs` and the tests use it.
- **D3 Measure in CI.** `DatabaseConcurrencyTests` stores 20 decisions through `DbTriageStore` with 20 contexts in parallel and
  reads with 20 more, then checks the count and that `journal_mode` is `wal`; it writes the elapsed time to the test output, so
  the pull request shows a measured number.
- **D4 Backup with WAL.** A copy of a running WAL database can miss the last writes in `yaar.db-wal`. The manual stops the
  container before the backup; the update steps become stop – back up – start the new version.

## Risks / Trade-offs
- [WAL needs shared memory on the same host; it does not work over network file systems] → the volume is a local Docker
  volume (manual "Before you start"); worker containers on other hosts come with Postgres (phase 5).
- [Two extra files in the volume] → the backup takes the whole volume anyway.
