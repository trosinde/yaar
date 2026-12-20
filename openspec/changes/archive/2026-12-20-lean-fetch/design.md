# Design: lean-fetch

## D1 Reading without a working copy
`CommitFiles(git, clone, commit).Read(path)`: normalized relative path, `..`, empty parts and rooted paths refused;
`git cat-file blob commit:path` with untrimmed output (line numbers stay right); cached per path for the run; null when
the commit has no such file. The blobless clone fetches the one blob on demand.

## D2 Diff
`git diff` with two commits in the bare clone prefetches the blobs of the changed files in one batch; `--name-only`
needs no blobs at all.

## D3 Visible waiting
`RepoCache.Log` is called before a first clone and before a fetch; `gym measure` prints it indented.

## D4 Housekeeping
No lease is held while reading. The clone's last-used time is touched when commits are ensured, so cleanup (30 days
unused) does not remove a clone in use.
