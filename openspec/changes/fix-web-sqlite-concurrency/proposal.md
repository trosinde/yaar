# Proposal: fix-web-sqlite-concurrency

## Why
YAAR Web opens its SQLite database with the plain connection string `Data Source=/data/yaar.db`: rollback journal, the
default wait of the driver. In that mode a writer locks out every reader and a reader blocks the writer, so pages, the job
queue, the decision sharing and the webhook wait on each other when several people decide on findings at the same time.
Owner, 20.12.2026: before thinking about Postgres, make SQLite fit for parallel use and measure it.

## What Changes
- The database runs in WAL mode (write-ahead log): readers never wait for the writer, the writer never waits for readers;
  one writer at a time stays. Set once at start, kept in the file.
- One connection string for every place that opens the database, with an explicit wait of 30 seconds for a busy database.
- A test in CI writes 20 decisions in parallel while 20 readers read, and reports the time; it fails on any error.
- Backup: the volume now also holds `yaar.db-wal` and `yaar.db-shm`; the manual takes the backup with the container stopped.

## Capabilities

### New Capabilities
- none

### Modified Capabilities
- `web-client`: the database serves parallel readers and writers without errors.

## Impact
- `src/Yaar.Web/Data/WebDb.cs`, `src/Yaar.Web/Program.cs`.
- Tests: `tests/Yaar.Web.Tests/DatabaseConcurrencyTests.cs`.
- Docs: manual chapter 16 ("Update": stop, back up, start), `docs/architecture.md` (data), decision 111, roadmap 13q.
- No screen changes.
