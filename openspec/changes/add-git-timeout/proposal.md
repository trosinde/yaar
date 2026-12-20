# Proposal: add-git-timeout

## Why
Architecture review 20.12.2026, finding 4: `GitRunner` waits for git without an end. YAAR Web runs one job at a time for all projects,
so one connection that hangs stops the reviews of every project until somebody restarts the container. A running
job cannot be stopped either.

## What Changes
- **Every git command has a time limit** of 30 minutes (`YAAR_GIT_TIMEOUT`, minutes); git itself gives up a server that sends nothing
  for five minutes. The message names the command, the limit and the setting.
- **Stop on the page Jobs** for admins of the project: a job that waits ends at once, a running one at its next step or
  while it waits for the server.

## Impact
- Code: `GitRunner`, `YaarEnvironment`, `ProjectWorkspace`, `ReviewJobs`, page Jobs. All clients get the time limit.
