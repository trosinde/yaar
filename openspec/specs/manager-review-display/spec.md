# manager-review-display Specification

## Purpose

How the manager shows a review: findings list with drill-down, code with the marked line and the comment as it will be posted. Introduced by `change-review-pages-to-design`.

## Requirements

### Requirement: Findings list with drill-down
"Go through findings" SHALL show all findings in a list and the chosen one beside it, SHALL move with Previous / Next
and the keys J / K, and SHALL show each decision in the list.

#### Scenario: Next finding
- **WHEN** the user presses J on the first of 15 findings
- **THEN** the second one is shown and selected in the list

### Requirement: Content rendered, not raw
The manager SHALL render Markdown from the core (finding text, comment, overview, rule text, wiki page) and SHALL show
code with syntax colours, line numbers and the finding's line marked; no page shows console text.

#### Scenario: Last run
- **WHEN** the user opens Last run
- **THEN** the overview shows as tables, without "Open as page"
