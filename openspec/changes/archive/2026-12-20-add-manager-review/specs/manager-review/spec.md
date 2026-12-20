## ADDED Requirements

### Requirement: To do
"To do" SHALL show the number of undecided findings with "Go through <n> findings", "Run review now" with the last
category and status, the pull requests with undecided findings (number, title, author, findings by severity), the
rules waiting in training (release, improve, untested) and the running jobs.

#### Scenario: Findings waiting
- **WHEN** the last run left 4 undecided findings in 2 pull requests
- **THEN** "To do" shows "Go through 4 findings" and both pull requests

### Requirement: Open pull requests
"Open pull requests" SHALL list the open pull requests into the project's target branch with title, author, last
review, "changed since review" when the source commit moved, findings and decided findings, with the filters "All
open", "Needs decision", "Changed since review" and "Not reviewed", and "Review selected".

#### Scenario: Changed since review
- **WHEN** a reviewed pull request got a new commit
- **THEN** its row says "changed since review" and posting its findings is refused until it is reviewed again

### Requirement: Run review
"Run review" SHALL offer category, status (observe and released, released only, observe only) and the pull requests
(all open, or the selected ones), skip pull requests without a new commit since their last review, show the most model
calls, run as a job with one line per pull request, and be cancellable. It SHALL post nothing.

#### Scenario: Skip unchanged
- **WHEN** two of six pull requests have no new commit since their last review
- **THEN** they are skipped and their saved results stay

### Requirement: Last run
"Last run" SHALL show the overview of the saved reviews per category as on the command line, its notes, "Open as page"
and "Go through all <n> findings".

#### Scenario: Overview
- **WHEN** reviews of three pull requests are saved
- **THEN** "Last run" shows the matrix of pull requests and rules with the findings

### Requirement: Going through findings
The queue SHALL show the undecided findings one at a time, most severe first, with pull request, rule, status, file and
line, the code around the line, and the comment as it will be posted. "Post" (P), "Wrong" (F) and "Skip" (S) SHALL
decide and go to the next finding; "Back" (K) SHALL return to the previous one. An optional reason SHALL be kept.

#### Scenario: Post
- **WHEN** the user presses P on a finding of an unchanged pull request
- **THEN** the comment is posted under the user's account, the decision is stored and the next finding is shown

#### Scenario: Wrong
- **WHEN** the user presses F
- **THEN** the finding becomes a good test case of its rule, the decision is stored and "Measure <rule> again now" is
  offered

### Requirement: Triage decisions
Decisions SHALL be stored per pull request next to the saved review with decision, reason, time and the finding's key
(source commit, rule, file, line), without code or finding text. A decision SHALL count only for the source commit it
was made on.

#### Scenario: New commit
- **WHEN** a pull request is reviewed again after a new commit
- **THEN** its findings are undecided again

### Requirement: Missed problem
"Report a missed problem" SHALL add a bad test case for a rule, file and line of the pull request (as `yaar review
missed`).

#### Scenario: Missed problem
- **WHEN** the user reports DEMO-001 at OrderWorker.cs line 11 of pull request 42
- **THEN** a bad case "bad: missed in pull request 42 …" is added to the rule
