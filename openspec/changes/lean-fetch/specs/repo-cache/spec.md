## ADDED Requirements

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
