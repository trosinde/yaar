# Design: add-repo-cache

## D1 git command line, no library

`git` runs as a process (`git -C <dir> ...`, no shell). Reasons: every developer machine and build agent has
git; Git's credential helper (Git Credential Manager on Windows) keeps working; LibGit2Sharp supports neither
partial clones nor worktrees well, and it would be a new package. Arguments are passed as an argument list,
never as one string. Output is read as UTF-8.

## D2 Layout

Cache root: option `--cache <dir>`, else environment variable `YADE_CACHE`, else
`<LocalApplicationData>/yade/cache` (Windows `%LOCALAPPDATA%\yade\cache`).

```text
<cache>/
  repos/<key>.git          bare clone, one per repository
  worktrees/<key>/<commit> worktree, one per commit (full 40-character id)
  locks/<key>.lock         held while the clone is changed
```

`<key>` is host and path of the URL, lower case, characters other than `a-z 0-9 . -` replaced by `_`, plus the
first 8 hex characters of SHA-256 of the normalized URL (so `org/a-b` and `org/a_b` differ). Example:
`dev.example.local_org_project_repo-3f2a9c1d`.

## D3 Clone and fetch

- First use: `git clone --bare --filter=blob:none <url> repos/<key>.git`. Blobs are loaded when a worktree needs
  them, so only the files of the checked-out commits are transferred. A server without filter support gets a full
  bare clone (git falls back by itself; the warning is logged).
- Later use: `git --no-lazy-fetch cat-file -e <commit>^{commit}` (git 2.44 or newer; without the option a
  blobless clone fetches a missing commit by id); if the commit exists, no network access. Otherwise
  `git fetch --filter=blob:none origin <ref>` (the branch or pull request ref the caller passes); if the commit is
  still missing afterwards, the call fails with `commit <id> not found in <ref>`.
- One process at a time changes a clone: exclusive lock file `locks/<key>.lock`, wait up to 5 minutes, then
  fail with `cache busy: <key>`.

## D4 Worktrees

- `git worktree add --detach worktrees/<key>/<commit> <commit>`; an existing, complete worktree is reused.
- A worktree is read-only by convention: YADE never writes into it.
- In use: the caller holds a `CacheLease`; while held, a file `<commit>.in-use-<process id>` sits next to the
  worktree folder (never inside it, so the working copy stays clean). Disposing the lease removes that file and
  touches `<commit>.last-used`, whose time is the last use.
- A leftover in-use file of a process that no longer runs is ignored.

## D5 Cleanup

`yade cache prune` (run by hand or by the scheduled run of change 9):

1. Remove worktrees not used for `--older-than` days (default 7), oldest first (`git worktree remove --force`,
   then `git worktree prune`).
2. If the cache is still above `--max-size` (default 10 GB): remove more worktrees, oldest first.
3. Remove bare clones without worktree that were not used for 30 days.

Worktrees in use are never removed. `yade cache list` prints one line per repository:
`<key>  <size MB>  <worktrees>  <last used yyyy-MM-dd>`.

## D6 Credentials

Only `https://`, `ssh://` and `file://` URLs are accepted. A URL with user information (`https://user:token@host/...`)
is rejected; only an ssh user name without password (`ssh://git@host/...`) is allowed:
`repository URL must not contain credentials; use the git credential helper`. Logs and errors show URLs
without query strings. Tests use `file://` repositories only.
