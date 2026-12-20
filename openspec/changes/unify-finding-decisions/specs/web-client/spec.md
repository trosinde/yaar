## ADDED Requirements

### Requirement: Decisions of YAAR Web survive a new review
YAAR Web SHALL keep decisions by the place of the finding and SHALL use the decision workflow of the application layer. At the
start it SHALL give decisions stored by number the place of their finding from the saved review of their commit; a decision
whose finding is not known any more SHALL stay in the database and count for no finding.

#### Scenario: Reviewed again while the page is open
- **WHEN** the pull request is reviewed again after a reviewer opened its findings, and the finding is not in the new review
- **THEN** the click changes nothing and the page says "The pull request was reviewed again meanwhile and this finding is not in the last review any more. Look at the findings again."

#### Scenario: Comment by the pipeline
- **WHEN** the pipeline posted a finding and a reviewer opens the findings
- **THEN** the finding shows "posted by <author of the comment>"
