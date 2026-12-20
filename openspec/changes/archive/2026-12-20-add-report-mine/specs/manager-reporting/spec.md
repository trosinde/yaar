## ADDED Requirements

### Requirement: Mine
The quality report and the review coverage SHALL offer "Mine", which keeps only the pull requests whose author is the person
signed in to Azure DevOps, and SHALL say whose pull requests are shown. No report SHALL show numbers per other person.

#### Scenario: Own pull requests
- **WHEN** Ada Example is signed in and ticks "Mine" on the review coverage of a period with two pull requests of hers and one of Ben Example
- **THEN** the report counts 2 completed pull requests and says "Only pull requests of Ada Example"

#### Scenario: Command line
- **WHEN** `yade report quality --project demo --mine` runs
- **THEN** the report covers only the pull requests of the person signed in to Azure DevOps
