## MODIFIED Requirements

### Requirement: Cleanup
`yaar cache prune` SHALL remove worktrees older than the age limit and, above the size limit, the oldest
worktrees first, then the least recently used clones without a worktree. It SHALL never remove a worktree in use or its
clone.

#### Scenario: Old worktree
- **WHEN** a worktree was last used 8 days ago and `yaar cache prune --older-than 7` runs
- **THEN** the worktree is removed and the clone stays

#### Scenario: Worktree in use
- **WHEN** a worktree is in use by a running process and is older than the age limit
- **THEN** prune keeps it

#### Scenario: Size limit
- **WHEN** the cache is above `--max-size`
- **THEN** prune removes the least recently used worktrees until the cache is below the limit

#### Scenario: Large clones
- **WHEN** the cache is above `--max-size` without any worktree left to remove
- **THEN** prune removes the least recently used clones until the cache is below the limit
