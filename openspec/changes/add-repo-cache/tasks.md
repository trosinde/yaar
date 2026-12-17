# Tasks: add-repo-cache

Start after pull request #4 (`add-rule-format`) is merged; the commands need `Yade.Cli`.

## 1. Git and layout

- [ ] 1.1 `GitRunner`: runs `git` with an argument list, returns exit code and output, throws with the command
  (URL without credentials) on failure. Verify: `GitRunnerTests` (version, failing command, no shell).
- [ ] 1.2 Cache root and repository key (design D2). Verify: `CacheLayoutTests` (option, `YADE_CACHE`, default;
  key examples incl. `org/a-b` vs `org/a_b`).
- [ ] 1.3 Reject URLs with credentials (design D6). Verify: `RepoCacheTests.Url_with_credentials_is_rejected`
  checks message and that the secret is in no output.

## 2. Clone, fetch, worktree

- [ ] 2.1 `RepoCache.Checkout(url, commit, ref)` with blobless bare clone, fetch only when the commit is missing,
  lock file (design D3). Verify: `RepoCacheTests` on a local `file://` repository: first checkout, known commit
  (no fetch recorded), new commit (fetch, no second clone), unknown commit message.
- [ ] 2.2 Worktree per commit and `CacheLease` (design D4). Verify: `RepoCacheTests.Five_runs_share_one_worktree`
  (parallel checkouts, one worktree, at most one fetch).

## 3. Cleanup and commands

- [ ] 3.1 `CachePruner` (design D5). Verify: `CachePrunerTests` (old worktree removed, clone kept; in-use worktree
  kept; size limit removes oldest first; stale in-use file of a dead process ignored).
- [ ] 3.2 `yade cache list` and `yade cache prune [--older-than <days>] [--max-size <GB>] [--cache <dir>]`.
  Verify: `CacheCommandTests` (output lines quoted in the spec, exit codes).

## 4. Documentation

- [ ] 4.1 `docs/repo-cache.md` (English): layout, limits, credentials, commands. Verify: review in the pull request.
- [ ] 4.2 The owner runs a checkout against a real repository locally (cache outside the repository). Verify: owner
  confirms the second run does not clone again (no repository data is committed).
