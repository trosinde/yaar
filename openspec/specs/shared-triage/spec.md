# shared-triage Specification

## Purpose

Decisions on findings shared with the team through the rule repository, with who decided (decisions 85, 86). Introduced by `add-shared-triage`.

## Requirements

### Requirement: Decisions are shared through the rule repository
Every decision on a finding (post, wrong, skip) SHALL be stored as one file on the branch `yade-stats` of the rule repository,
below `triage/<repository key>/pr<N>/`. The file SHALL hold repository, pull request, source commit, rule, file, line,
decision, reason, the deciding person's display name and id, the time and the YADE version, and SHALL hold no code and no
finding text. A file SHALL never be changed or deleted.

#### Scenario: Decision pushed
- **WHEN** a person posts a finding and the rule folder has a remote `origin`
- **THEN** a new file under `triage/` is pushed to `yade-stats` and the local decision is marked shared

#### Scenario: Offline
- **WHEN** the push fails
- **THEN** the decision counts on the computer, the findings page says "1 decision not shared yet: <reason>" and the next
  reading of pull requests or findings pushes it again

#### Scenario: Switched off
- **WHEN** `yade.json` has `"triage": { "shared": false }`
- **THEN** decisions stay on the computer only, as before

### Requirement: Everyone sees the team's decisions
Reading pull requests and findings SHALL merge the decisions on the branch with the local ones; the newest decision on a
finding SHALL count. A decision SHALL match the finding of the same source commit, rule and file whose line is nearest and
at most `triage.lineTolerance` lines away (default 3).

#### Scenario: Decided by someone else
- **WHEN** Demo Reviewer marked a finding wrong and another person opens the findings of that pull request
- **THEN** the list shows "wrong · Demo Reviewer" in the column State, the queue starts at the first open finding, and the
  chosen finding says "Marked wrong by Demo Reviewer on <date>: <reason>"

#### Scenario: Two lines apart
- **WHEN** the other person's review puts the same finding on line 12 instead of 11
- **THEN** the decision matches it

#### Scenario: Different decisions
- **WHEN** two people decided the same finding differently
- **THEN** the newer decision counts and the list marks it "⚠ different decisions"

### Requirement: Never post twice
A finding SHALL count as posted when a YADE comment naming its rule stands at its file and line (± tolerance) on the pull
request. Post SHALL then post nothing and record the decision.

#### Scenario: Already commented
- **WHEN** a YADE comment for the finding is already on the pull request and the person presses P
- **THEN** the manager says "Already on pull request 42." and nothing is posted

### Requirement: Settings
Settings › Project › rule repository settings SHALL edit `triage.shared` ("Share decisions with the team through the rule
repository") and `triage.lineTolerance` ("Lines a shared decision may be off").

#### Scenario: Saved
- **WHEN** the person unticks "Share decisions" and saves
- **THEN** `yade.json` has `"triage": { "shared": false, "lineTolerance": 3 }`

### Requirement: Changing a decision
A decided finding SHALL get a new decision with "Change decision" (key C). Changing a decision of someone else SHALL ask
first and SHALL need a reason. Leaving "posted" SHALL answer the YADE comment "Withdrawn: <reason>" and close its thread;
leaving "wrong" SHALL delete the test case that "wrong" added and publish the deletion with the next review feedback. The
new decision SHALL be a new record; the newest SHALL count, also for precision.

#### Scenario: Withdraw a comment
- **WHEN** Carla Reviewer's YADE comment stands on a finding and another person changes it to skip with the reason "Generated code"
- **THEN** the thread is answered "Withdrawn: Generated code" and closed, and the finding shows "skipped"

#### Scenario: Reason missing
- **WHEN** a person changes someone else's decision without a reason
- **THEN** nothing changes and the page asks for a reason

#### Scenario: Take back a test case
- **WHEN** a finding marked wrong is changed to skip
- **THEN** its test case under `feedback/` is deleted and the next review feedback removes it from the rule branch

### Requirement: Changing a decision in YADE Web
YADE Web SHALL offer "Change decision" under a decided finding to every member of the project. Changing someone else's
decision SHALL need a reason. The comment and the test case SHALL be taken back as in the manager; the test case SHALL
leave the rule repository with the next "Commit and push". The decision row SHALL be replaced and the audit log SHALL keep
the old decision.

#### Scenario: Reviewer changes the admin's decision
- **WHEN** vera opens "Change decision" on the finding admin posted, writes a reason and clicks "Skip instead"
- **THEN** the comment is answered "Withdrawn: <reason>" and closed, the finding shows "skipped by vera" and the audit log
  says "changed finding 1 … from posted by admin to skipped"
