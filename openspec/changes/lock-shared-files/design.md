# Design: lock-shared-files

- **D1 One class**: `SharedFile` holds writing, reading and locking; the next shared file uses it instead of its own way.
- **D2 Lock files stay** after use. Deleting one lets a waiting process hold the deleted file while a third creates a new one.
- **D3 Reviews need no lock**: a review is written whole by one run, and the newest one counts.
- **D4 Set aside instead of an error**: an error would block the pull request until somebody finds the file; the comments posted
  already are still seen through their threads (change unify-finding-decisions).
- **D5 Settings files** get the write in one step but no lock: a person changes them, one click at a time.
