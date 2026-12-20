# Design: change-web-jobs

- **D1 One at a time per project** stays, because jobs of a project share the rule folder and its model account. Three projects at once is a
  constant: more would only share the same endpoint and disk. Workers of their own come with phase 2.
- **D2 Not again by itself after a crash.** The job may be what killed the server, and a review costs money. The schedule finds a pull request
  without a current review anyway.
- **D3 The database holds only what waits or runs.** History stays in the audit log; the list of ended jobs is a convenience in memory.
- **D4 "Update rules" stays in the page request**: the person clicks it and waits for the answer, and git has a time limit.
