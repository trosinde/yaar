## ADDED Requirements

### Requirement: Reporting in the browser
YAAR Web SHALL show the quality report, rule effectiveness and review coverage of the chosen project to every person with a
role in it, with the same numbers as the manager and `yaar report <report> --format json` for the same period and options.
The quality report SHALL read saved reviews only and SHALL NOT call a model when it is opened or its options change.

#### Scenario: Reviewer opens the quality report
- **WHEN** a reviewer of project demo opens Reporting › Quality
- **THEN** the page "Quality report" shows the cards and the table "By rule" for the last 90 days, and no job is queued

#### Scenario: Same numbers as the command line
- **WHEN** the quality report of the demo project is shown for a period and `yaar report quality --format json` runs over the
  same saved reviews and period
- **THEN** reviewed pull requests, the share with critical or major and the rows of "By rule" are equal

#### Scenario: Other project
- **WHEN** a reviewer opens a report with the address of a project without a role
- **THEN** the page says "You have no access to this page." with status 403

### Requirement: Options of the quality report
The quality report SHALL offer the period, "with open pull requests", rules "released" or "released and observe",
"Compare periods" and "Group by" path or team, and SHALL download as Markdown and HTML. "Group by" team SHALL only be offered
when the project has teams in `yaar.json`.

#### Scenario: Compare periods
- **WHEN** a person ticks "Compare periods" and clicks "Apply"
- **THEN** the cards show the change in points against the period of the same length before, and "By rule" shows the column
  "Trend"

#### Scenario: Download
- **WHEN** a person clicks "Download HTML"
- **THEN** the browser receives the HTML of the report of the shown period and options

### Requirement: Review new pull requests for the report
"Review new pull requests" SHALL be offered only to server admins and project admins of the project when pull requests of the
period are not covered by the rules in scope; it SHALL show the estimate and queue the reviews only after "Start". A reviewer
SHALL see how many pull requests are not covered, without the button.

#### Scenario: Admin
- **WHEN** a project admin clicks "Review 3 new pull requests" and then "Start"
- **THEN** a job "Quality report" reviews the three pull requests and the report counts them after it is done

#### Scenario: Reviewer
- **WHEN** a reviewer sends the form of "Review new pull requests" directly
- **THEN** nothing is queued and the page says "You have no access to this page."

### Requirement: Rule effectiveness and coverage in the browser
Rule effectiveness SHALL list per rule status, reviews, applicable, findings, decisions, precision and the readiness "From
observe to released"; "Read comment threads" and "Collect statistics now" SHALL be offered to admins of the project only.
Review coverage SHALL show the reviewer group, the months and the merged pull requests without a review of the group that
YAAR found critical or major. No report SHALL show numbers per person.

#### Scenario: Reviewer reads effectiveness
- **WHEN** a reviewer opens Reporting › Rule effectiveness
- **THEN** the table is shown without "Collect statistics now" and "Read comment threads"
