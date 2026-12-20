# Proposal: add-repo-cache

## Why

Review, scheduled run, quality report and gym all need the source code of a pull request. A full clone per pull
request costs time and network traffic, and the gym checks out the same baseline five times per model. The
concept (section 3, "Repo Cache") asks for one clone per repository and machine, incremental `git fetch` and a
worktree per commit.

## What Changes

- `Yade.Core`: `RepoCache` gives a read-only working copy of a commit: `Checkout(repositoryUrl, commit, ref)`.
  - One bare, blobless clone per repository and machine; later calls fetch only what is missing.
  - A commit that is already in the clone is not fetched again.
  - One worktree per commit, shared by all runs that need that commit (gym: five runs, one checkout).
  - Cleanup by age and size limit; worktrees in use are never removed.
- Credentials are never stored: no user or token in a cached URL, Git's credential helper supplies them.
- `yade cache list` and `yade cache prune [--older-than <days>] [--max-size <GB>]`.
- Not in this change: reading pull requests from a host (Azure DevOps, GitHub), diffs (change 8).

## Impact

- New capability `repo-cache`.
- Uses the `git` command line (2.44 or newer) as a process; no new package.
- Needs `Yade.Cli` from `add-rule-format` (pull request #4) for the commands.
