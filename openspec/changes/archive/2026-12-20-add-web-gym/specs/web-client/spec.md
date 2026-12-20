## ADDED Requirements

### Requirement: Training in the browser
Project admins and server admins SHALL see the rules of a project with their next step, SHALL measure a rule in the gym
as a job of the container, SHALL read the stored result and SHALL release a rule as observe or released when the gym
proposes it.

#### Scenario: Measure and release
- **WHEN** a project admin clicks "Measure" on a draft rule with test cases and later "Release as observe" on its gym page
- **THEN** the job ends "done", the result table is shown and the release is a commit in the local rule folder

### Requirement: Nothing reaches the rule repository without a click
Releases and pull request cases SHALL stay in the local rule folder until an admin clicks "Commit and push". The page
SHALL show how many commits wait and which files changed.

#### Scenario: Push
- **WHEN** an admin clicks "Commit and push"
- **THEN** the changes are committed, the branch is pushed and the page shows "0 commit(s) to push"

### Requirement: Reviewers do not train
Reviewers SHALL have no Train and the server SHALL refuse its pages with "You have no access to this page.".

#### Scenario: Reviewer opens Train
- **WHEN** a reviewer opens `/train`
- **THEN** the page says "You have no access to this page."
