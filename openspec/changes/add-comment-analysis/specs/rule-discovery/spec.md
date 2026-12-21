## ADDED Requirements

### Requirement: Candidates without OpenCode
YAAR SHALL find rule candidates from the collected review comments with the project's model access, in the manager, the
command line and YAAR Web, after showing the estimated cost, and SHALL keep the results locally without names.

#### Scenario: Three equal comments become one candidate
- **WHEN** three comments about the same problem, two German and one English, in two pull requests are analysed and the thresholds are 3 comments and 2 pull requests
- **THEN** one candidate with an English title is shown, counted 3 comments and 2 pull requests, and preselected

#### Scenario: Covered candidate
- **WHEN** the model assigns a candidate to an existing rule
- **THEN** it is not preselected and offers "Add N as cases" for that rule

#### Scenario: Estimate first
- **WHEN** an admin starts the analysis in YAAR Web
- **THEN** the estimate card with "Start" comes before any model call

### Requirement: Drafts from chosen candidates
"Create N drafts and measure" SHALL write one English draft rule per chosen candidate with one synthetic bad and one
synthetic good case and SHALL start a measurement in the gym, cheapest model first.

#### Scenario: Draft and measurement
- **WHEN** the person creates drafts for two candidates
- **THEN** two rules with status draft and their cases are in the rule folder and two measurements run

### Requirement: Skipped candidates stay away
"Skip" SHALL record the candidate in `evaluation/discovery.md`; a later analysis SHALL not offer a candidate with the
same title again.

#### Scenario: Second analysis
- **WHEN** a skipped candidate is found again
- **THEN** it is not in the table
