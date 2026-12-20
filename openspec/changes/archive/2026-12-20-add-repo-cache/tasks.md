# Tasks: add-repo-cache

Start after pull request #4 (`add-rule-format`) is merged; the commands need `Yaar.Cli`.

## 1. Git and layout

- [x] 1.1 `GitRunner`: runs `git` with an argument list, returns exit code and output, throws with the command
  (URL without credentials) on failure. Verify: `GitRunnerTests` (version, failing command, no shell).
- [x] 1.2 Cache root and repository key (design D2). Verify: `CacheLayoutTests`, `RepoCacheTests.Supported_urls_are_accepted` (option, `YAAR_CACHE`, default;
  key examples incl. `org/a-b` vs `org/a_b`).
- [x] 1.3 Reject URLs with credentials (design D6). Verify: `RepoCacheTests.Url_with_credentials_is_rejected`
  checks message and that the secret is in no output.

## 2. Clone, fetch, worktree

- [x] 2.1 `RepoCache.Checkout(url, commit, ref)` with blobless bare clone, fetch only when the commit is missing,
  lock file (design D3). Verify: `RepoCacheTests` on a local `file://` repository: first checkout, known commit
  (no fetch recorded), new commit (fetch, no second clone), unknown commit message.
- [x] 2.2 Worktree per commit and `CacheLease` (design D4). Verify: `RepoCacheTests.Five_runs_share_one_worktree`
  (parallel checkouts, one worktree, at most one fetch).

## 3. Cleanup and commands

- [x] 3.1 `CacheMaintenance` (design D5). Verify: `CacheMaintenanceTests` (old worktree removed, clone kept; in-use worktree
  kept; size limit removes oldest first; stale in-use file of a dead process ignored).
- [x] 3.2 `yaar cache checkout <url> <ref> <commit>`, `yaar cache list` and `yaar cache prune [--older-than <days>] [--max-size <GB>] [--cache <dir>]`.
  Verify: `CacheCommandTests`, `CacheMaintenanceTests.List_shows_one_line_per_repository` (output lines quoted in the spec, exit codes).

## 4. Documentation

- [x] 4.1 `docs/repo-cache.md` (English): layout, limits, credentials, commands. Verify: review in the pull request.
- [ ] 4.2 The owner runs `yaar cache checkout` against a real repository locally (cache outside the repository). Verify: owner
  confirms the second run does not clone again (no repository data is committed).
