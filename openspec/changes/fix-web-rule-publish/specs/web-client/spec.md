## MODIFIED Requirements

### Requirement: Nothing reaches the rule repository without a click
Releases and pull request cases SHALL stay in the local rule folder until an admin clicks "Commit and push". The page
SHALL show how many commits wait and which files changed. In Azure DevOps the click SHALL open a pull request into the rule branch
that completes by itself and never bypasses a policy; elsewhere it SHALL push the branch.

#### Scenario: Push
- **WHEN** an admin clicks "Commit and push" and the pull request completes
- **THEN** the changes are on the rule branch and the page shows "0 commit(s) to push"

#### Scenario: A policy waits
- **WHEN** the pull request waits for a reviewer and an admin clicks "Commit and push" again
- **THEN** no second pull request is opened and the page names the open one

## ADDED Requirements

### Requirement: The rule folder never gets stuck
An update of the rules SHALL keep releases and test cases that wait on top of the newest rules. When both sides changed the same
place, nothing SHALL change, the page SHALL name the files and offer "Take the rule branch", which keeps the server's work in
a local branch. Reviews SHALL go on with the rules the server has and SHALL say so.

#### Scenario: The branch moved
- **WHEN** a release waits and the manager publishes a gym result to the rule branch
- **THEN** "Update rules" brings the result, the release still waits, and "Commit and push" goes through

#### Scenario: Conflict
- **WHEN** the rule branch deprecated the rule this server released
- **THEN** the page says "Nothing was changed: the rule folder and the branch 'main' changed the same place: <file>.", and a review names the conflict in its result
