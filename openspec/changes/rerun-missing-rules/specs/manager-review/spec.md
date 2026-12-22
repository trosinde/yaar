## MODIFIED Requirements

### Requirement: Run review
"Run review" SHALL offer category, status (observe and released, released only, observe only) and the pull requests
(all open, or the selected ones), run only the rules without a result for the current commit unless switched off, show the most model
calls, run as a job with one line per pull request, and be cancellable. It SHALL post nothing.

#### Scenario: Skip unchanged
- **WHEN** two of six pull requests have no new commit since their last review and no rule is missing
- **THEN** they are skipped and their saved results stay

#### Scenario: Some rules missing
- **WHEN** 3 of 41 rules have no valid result for the commit of a pull request
- **THEN** the estimate counts 3 calls for it and its line says "3 rules run, 38 kept" with the cost of these 3
