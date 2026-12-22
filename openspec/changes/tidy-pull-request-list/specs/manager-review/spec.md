## MODIFIED Requirements

### Requirement: Missed problem
"Report a missed problem …" SHALL belong to the pull request, not to a finding. It SHALL ask for a rule of the review, a file, an
optional line and what the rule missed, and SHALL add a bad test case with that comment (as `yaar review missed`). It SHALL be
offered on the page of the findings, also when the review found nothing, and SHALL NOT take a column in "Open pull requests".

#### Scenario: Missed problem
- **WHEN** the user reports DEMO-001 at OrderWorker.cs line 11 of pull request 42 with "The exception is swallowed."
- **THEN** a bad case "bad: missed in pull request 42 …" with the comment is added to the rule

#### Scenario: Pull request without findings
- **WHEN** the review of pull request 43 found nothing and the user opens it from "Open pull requests"
- **THEN** the page shows its title and its rules, and "Report a missed problem …" opens the form for pull request 43

#### Scenario: No comment
- **WHEN** the field "What did the rule miss?" is empty
- **THEN** "Add bad case" is disabled
