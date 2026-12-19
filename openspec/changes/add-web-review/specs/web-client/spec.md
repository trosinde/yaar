## ADDED Requirements

### Requirement: Reviews in the browser
YADE Web SHALL show the open pull requests of a project's code repositories with the findings of their last review by
severity and how many are decided, and SHALL let every member of the project go through the findings with "Post",
"Wrong (false positive)" with a reason, and "Skip".

#### Scenario: Post a finding
- **WHEN** a member clicks "Post" on a finding
- **THEN** the finding is posted as comment in the pull request and shows "posted by <user>"

#### Scenario: Wrong without a reason
- **WHEN** a member clicks "Wrong (false positive)" without a reason
- **THEN** the page says "Say why the finding is wrong; without a reason it is not stored."

### Requirement: Only admins start a review by hand
"Review selected" SHALL be shown only to server admins and project admins of the project. The server SHALL refuse a
start by anybody else with "Only admins of this project start a review by hand.".

#### Scenario: Reviewer
- **WHEN** a reviewer opens "Open pull requests"
- **THEN** there is no "Review selected" and no checkbox, and the page says "Reviews start by schedule or webhook; you go through their findings. Admins of the project start one by hand."

### Requirement: Reviews run in the container
Reviews SHALL run in a queue of the server, one after the other, independent of the browser. "Jobs" SHALL show each
review with who or what started it, its state and its step.

#### Scenario: Browser closed
- **WHEN** an admin starts a review and closes the browser
- **THEN** the review finishes and its findings are there at the next visit

### Requirement: Scheduled reviews
A project SHALL have "Review new pull requests and new commits automatically", off by default, with an interval in
minutes. A pull request whose current commit has a saved review SHALL not be reviewed again.

#### Scenario: Unchanged pull request
- **WHEN** the schedule runs and pull request 42 has a saved review of its current commit
- **THEN** no review of pull request 42 is queued
