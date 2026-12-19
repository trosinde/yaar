## ADDED Requirements

### Requirement: To do by area
"To do" SHALL show one block for Review (pull requests with undecided findings, "Run review now") and one for Train (rules with their next
step), each with a link to its area. A line SHALL have exactly one button for its next step. "Go through n findings" SHALL be the only
primary button of the page.

#### Scenario: Open the area
- **WHEN** the user clicks "Open Train"
- **THEN** the area Train opens with "Rules"

#### Scenario: Nothing to do
- **WHEN** no finding and no rule waits
- **THEN** the page says "Nothing waits for you."
