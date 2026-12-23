## ADDED Requirements

### Requirement: Ids of rules and pull requests are links
Every id of a rule and every number of a pull request the manager shows SHALL be a link: a rule id to the rule in Train, a pull request number to its
findings, and without a review to the pull request in the browser, marked with ↗. Exceptions SHALL be listed in the UI guideline with their reason.

#### Scenario: Pull request on Last run
- **WHEN** the user clicks "#42" on "Last run" and its review has findings
- **THEN** the findings of pull request 42 are shown

#### Scenario: Review without findings
- **WHEN** the review of pull request 43 found nothing and the user clicks "#43"
- **THEN** its page in YAAR is shown, where a missed problem can be reported

#### Scenario: Pull request without a review
- **WHEN** pull request 44 was not reviewed
- **THEN** "#44 ↗" opens the pull request in the browser

#### Scenario: Rule in a column header
- **WHEN** the user clicks "DEMO-001" in the header of "Last run"
- **THEN** the rule DEMO-001 is shown in Train

#### Scenario: Rule in a report
- **WHEN** the user clicks a rule id in Costs, Performance, Rule effectiveness, Quality report or Review coverage
- **THEN** that rule is shown in Train

#### Scenario: Rule is gone
- **WHEN** a report names a rule that is not in the rule folder any more
- **THEN** its id is plain text with the tooltip "Not in the rule folder any more"

### Requirement: Fixed check of the links in every pull request
The pipeline SHALL fail when a screen of the manager or of YAAR Web shows a rule id or a pull request number without a link and without an exception in the
guideline. It SHALL check the source of every screen and the rendered pages with demo data, and SHALL name page and text.

#### Scenario: New table without links
- **WHEN** a pull request adds a table with a plain column for the rule id
- **THEN** the build fails and names the file and the line

#### Scenario: Id in a composed text
- **WHEN** a page shows "DEMO-001 · 3 findings" as one text without a link
- **THEN** the check of the rendered pages fails and names the page and the text

#### Scenario: New page
- **WHEN** a page is added and the check of the rendered pages does not open it
- **THEN** the build fails

#### Scenario: Exception not used any more
- **WHEN** the guideline lists an exception that no screen has
- **THEN** the build fails
