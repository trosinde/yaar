# Design: fix-cache-limits

- **D1 Worktrees first, clones after**: a worktree is made again from the clone, a clone only from the server.
- **D2 Rename, then delete**: renaming takes one step, so the name is free at once; files still in use go with the next daily clean-up.
- **D3 The clean-up deletes only renamed folders.** A folder without a project in the database is left alone, because after a restored
  or lost database that would be every project.
