# Proposal: lean-fetch

## Why
The owner's first measurement on a real pull request hung for minutes at "fetching the pull request into the cache".
The clone was there, but the gym checked out a working copy of the head commit; in the blobless clone git then loads
the content of every file of the repository. The model only ever sees the diff and the files it asks for.

## What Changes
- Gym pull request cases, `review run` and `review show` use no working copy: commits are ensured in the clone,
  `git diff` runs in the clone (fetches only the changed files), the read tool reads single files with
  `git cat-file blob <commit>:<path>`.
- `gym measure` says what it waits for: first clone (commits only) and fetching a ref.
- Decision 30, `docs/repo-cache.md`.

## Impact
New `CommitFiles`, `CaseInput`, `Reviewer`, `ReviewCommand`, `RepoCache` (log), `GitRunner` (untrimmed output),
`GymCommand`, tests.
