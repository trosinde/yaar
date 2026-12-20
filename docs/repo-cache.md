# Repository cache

Review, gym and reports need the files of a commit. YAAR keeps one clone per repository and machine and
fetches only what is missing.

```text
yaar cache checkout <url> <ref> <commit> [--cache <dir>]   prints the folder with the files of <commit>
yaar cache list [--cache <dir>]                             one line per repository
yaar cache prune [--older-than <days>] [--max-size <GB>] [--cache <dir>]
```

## Where

`--cache <dir>`, else the environment variable `YAAR_CACHE`, else `%LOCALAPPDATA%\yaar\cache` (Windows) or
`~/.local/share/yaar/cache` (Linux).

```text
<cache>/
  repos/<key>.git                  bare clone without file contents (blobless), one per repository
  repos/<key>.last-used            time of the last checkout
  worktrees/<key>/<commit>/        files of one commit, shared by every run on that commit
  worktrees/<key>/<commit>.last-used
  worktrees/<key>/<commit>.in-use-<process>-<lease>   exists while a run uses the folder
  locks/<key>.lock                 held while the clone changes
```

`<key>` is host and path of the URL plus 8 characters of a hash, e.g. `dev.example.local_org_project__git_repo-3f2a9c1d`.

## How a checkout works

1. No clone yet: `git clone --bare --filter=blob:none`. File contents are loaded only for checked-out commits.
2. Commit already in the clone: no network access.
3. Commit missing: `git fetch origin <ref>`; still missing → `commit <id> not found in <ref>`.
4. No folder for the commit yet: `git worktree add --detach`.

Gym measurements, `review run` and `review show` do **not** check out a working copy (change lean-fetch): they make
sure the commits are in the clone (steps 1 to 3), run `git diff` in the clone, which fetches only the contents of the
changed files, and read further files one by one with `git cat-file blob <commit>:<path>` when the model asks for
them. The first measurement on a large repository therefore loads the changed files, not the whole tree.

Only one process changes a clone at a time; another waits up to 5 minutes, then fails with `cache busy: <key>`.
The working copy is read only by convention: YAAR never writes into it.

## Cleanup

`yaar cache prune`:

1. removes worktrees not used for `--older-than` days (default 7),
2. then clones without worktrees that were not used for 30 days,
3. then, above `--max-size` GB (default 10), the least recently used worktrees, and when that is not enough the least recently
   used clones; the next review clones again.

YAAR Web does this once a day for every project, with the same limits.

A worktree in use is never removed. An in-use marker of a process that no longer runs is ignored.

`yaar cache list` prints `<key>  <size MB>  <worktrees>  <last used yyyy-MM-dd>`.

## Credentials

Only `https://`, `ssh://` and `file://` URLs. A URL with a token or password is rejected:

```text
error: repository URL must not contain credentials; use the git credential helper (Parameter 'url')
```

Git asks its credential helper (Git Credential Manager on Windows); YAAR never stores credentials and git never
prompts on the terminal (`GIT_TERMINAL_PROMPT=0`).

Requires git 2.44 or newer.
