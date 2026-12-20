# repo-cache Specification

## Purpose

The local repository cache: one clone per repository and computer, fetching only new commits, a worktree per commit. Introduced by `add-repo-cache`.

## Requirements

### Requirement: One clone per repository
The cache SHALL keep one bare clone per repository URL and machine and SHALL never clone a repository again
while its clone exists.

#### Scenario: First checkout
- **WHEN** a commit of a repository that is not in the cache is checked out
- **THEN** the repository is cloned once and a worktree with that commit is returned

#### Scenario: Known commit
- **WHEN** a commit that is already in the clone is checked out again
- **THEN** git is not asked to fetch and the existing worktree is returned

#### Scenario: New commit
- **WHEN** the remote has a new commit and that commit is checked out
- **THEN** the existing clone is fetched (not cloned again) and a new worktree with the new commit is returned

#### Scenario: Unknown commit
- **WHEN** the commit is not in the given ref after fetching
- **THEN** the checkout fails with `commit <id> not found in <ref>`

### Requirement: Worktree per commit
Each commit SHALL have at most one worktree. Several runs on the same commit SHALL share it.

#### Scenario: Gym runs
- **WHEN** five runs check out the same commit at the same time
- **THEN** there is one worktree and the repository is fetched at most once

### Requirement: Cleanup
`yaar cache prune` SHALL remove worktrees older than the age limit and, above the size limit, the oldest
worktrees first. It SHALL never remove a worktree in use.

#### Scenario: Old worktree
- **WHEN** a worktree was last used 8 days ago and `yaar cache prune --older-than 7` runs
- **THEN** the worktree is removed and the clone stays

#### Scenario: Worktree in use
- **WHEN** a worktree is in use by a running process and is older than the age limit
- **THEN** prune keeps it

#### Scenario: Size limit
- **WHEN** the cache is above `--max-size`
- **THEN** prune removes the least recently used worktrees until the cache is below the limit

### Requirement: No credentials in the cache
The cache SHALL NOT store credentials. A repository URL with a password or token, or any https URL with user
information, SHALL be rejected.

#### Scenario: Token in URL
- **WHEN** a checkout is called with `https://user:secret@dev.example.local/org/repo`
- **THEN** it fails with `repository URL must not contain credentials; use the git credential helper` and the
  secret appears in no output or file

### Requirement: Cache commands
`yaar cache checkout <url> <ref> <commit>` SHALL print the folder of the worktree. `yaar cache list` SHALL print one line per repository with key, size in MB, number of worktrees and last use.
`yaar cache prune` SHALL print every removed worktree and the size freed.

#### Scenario: List
- **WHEN** the cache holds one repository with two worktrees
- **THEN** `yaar cache list` prints one line `<key>  <size MB>  2  <yyyy-MM-dd>`

### Requirement: Pull request input without a working copy
Gym measurements and reviews SHALL build the diff in the clone and read files one by one, without checking out a
working copy.

#### Scenario: Pull request case
- **WHEN** a pull request case is prepared from the cache
- **THEN** its diff contains the change, `read_file` returns the file of the head commit and no `worktrees` folder is
  created

#### Scenario: Path outside the repository
- **WHEN** the model asks `read_file` for `../outside.txt` or `a/../../file.txt`
- **THEN** the read is refused
