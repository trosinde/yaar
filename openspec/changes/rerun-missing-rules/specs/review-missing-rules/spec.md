## ADDED Requirements

### Requirement: Only missing rules run
A repeated review of the same source commit SHALL run only the selected rules without a valid result. A result SHALL be valid when the rule did
not fail and ran with the current rule text and the current model. A new commit SHALL run all selected rules.

#### Scenario: Failed rule
- **WHEN** 2 of 40 rules failed and the review runs again at the same commit
- **THEN** these 2 rules run and the results of the other 38 are kept

#### Scenario: New rule
- **WHEN** a rule was added after the review
- **THEN** only this rule runs

#### Scenario: Changed rule
- **WHEN** the instructions of a rule changed after the review
- **THEN** only this rule runs and its new findings replace the old ones

#### Scenario: Only the severity changed
- **WHEN** the severity of a rule changed from minor to major
- **THEN** the rule does not run and its findings show major

#### Scenario: New commit
- **WHEN** the pull request has a new commit
- **THEN** all selected rules run

#### Scenario: Review saved before
- **WHEN** a saved review has no rule versions
- **THEN** its results count as valid and only its failed and absent rules run

#### Scenario: Everything wanted
- **WHEN** `yaar review run --project demo --pr 42 --all` runs
- **THEN** all selected rules run

### Requirement: Results are merged
The results of a repeated review SHALL be merged into the saved review of the commit. Findings of rules that did not run SHALL stay with their
decisions. Results of rules that are gone, disabled or back in draft SHALL be removed.

#### Scenario: Decision stays
- **WHEN** finding 1 of DEMO-001 was posted and a rerun of DEMO-002 adds a critical finding
- **THEN** the finding of DEMO-001 is still decided as posted, whatever its number is now

#### Scenario: Rule back in draft
- **WHEN** a rule went back to draft and the review runs again
- **THEN** its findings are no longer in the review

### Requirement: Automatic runs give up on a failing rule
Automatic runs SHALL leave out a rule that failed 3 times with used tokens at the same commit, rule text and model, and SHALL say so. A run started
by a person SHALL run it.

#### Scenario: Fourth automatic run
- **WHEN** a rule failed in 3 runs at the same commit
- **THEN** the next automatic run does not call the model for it and says "1 rule failed 3 times, left out"

#### Scenario: Endpoint not reachable
- **WHEN** the endpoint did not answer in 3 runs
- **THEN** the next automatic run tries the rule again
