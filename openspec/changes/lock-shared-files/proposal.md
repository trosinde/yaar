# Proposal: lock-shared-files

## Why
Architecture review 20.12.2026, finding 6: the manager, the command line and scheduled runs use the same files at the same time, and only
the clone cache had a lock. Two decisions made at the same moment: one was lost. A file read while it was written looked damaged, a
damaged decision file counted as "no decision yet", and the next decision wrote over it. Two processes in the statistics
clone cleaned each other's files away.

## What Changes
- **Files appear in one step**: reviews, decisions and YAAR's settings are written next to the file and then put in place.
- **Decisions are changed under a lock** per pull request: read, change, write.
- **A damaged decision file is set aside** as `<name>.damaged`, never written over.
- **One process at a time in a statistics clone.**

## Impact
- Code: new `SharedFile` in `Yaar.Core`; `TriageStore`, `ReviewStore`, `StatsBranch`, settings files. YAAR Web keeps its
  decisions in the database and gains the same for reviews and statistics.
- The formats stay. Next to the files there is a folder `locks` with empty files.
