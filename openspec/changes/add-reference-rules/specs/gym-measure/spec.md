## ADDED Requirements

### Requirement: Dry run with a state before the change
A dry-run case SHALL be able to hold files as they were before the change (`- before: <path>` with a code block). The model SHALL get the
difference as a review would, and SHALL be able to read every file of the case.

#### Scenario: Changed file
- **WHEN** a case holds the same path as `before` and as `file`
- **THEN** the diff holds the changed lines with three lines of context, and `read_file` returns the whole file after the change

#### Scenario: Unchanged file
- **WHEN** a case holds a path only as `before`
- **THEN** the file does not stand in the diff, and `read_file` returns it, also when it is outside `applies_to`

#### Scenario: New file
- **WHEN** a case holds a path only as `file`
- **THEN** the whole file stands in the diff as new
