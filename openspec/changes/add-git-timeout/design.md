# Design: add-git-timeout

- **D1 In `GitRunner`, not at the callers**: it is the only place that starts git, so no call can forget the limit.
- **D2 30 minutes**: the first clone of a large repository has to fit in; a stalled connection ends after five minutes anyway
  (`http.lowSpeedTime`).
- **D3 A stop ends only commands that talk to the server** (clone, fetch, ls-remote, push). One that changes a folder runs to its end –
  seconds – because a killed git leaves its lock file and the next command refuses. The time limit ends every command.
- **D4 The whole process tree ends**, because git waits in a child process for the server.
- **D5 Who may start may stop**: the same right as "Review selected"; the server checks it again.
