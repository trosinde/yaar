# Proposal: fix-cache-limits

## Why
Architecture review 20.12.2026, findings 7 and 8:
- The size limit of the repository cache removed only worktrees. The clones fill with file contents at every review and are
  often the larger part, so the cache stayed above the limit. YAAR Web never cleaned up at all; its volume only grew.
- A deleted project of YAAR Web left its folder behind: rules, reviews, cache. A new project of the same name found them.

## What Changes
- **The limit counts**: when worktrees are not enough, the least recently used clones go too. What is in use stays.
- **YAAR Web cleans up once a day**, every project, with the limits of the command line (7 days, 10 GB).
- **Deleting a project stops its jobs and deletes its files.** A new project of the same name starts empty.

## Impact
- Code: `CacheMaintenance`, `ProjectWorkspace`, `ProjectStore`, `ReviewScheduler`. After a prune the next review may clone again.
