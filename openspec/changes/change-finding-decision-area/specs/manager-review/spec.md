## MODIFIED Requirements

### Requirement: Rules in this review
The finding queue SHALL show for the pull request of the chosen finding what the rules of the review did, outside the card of
the finding, as one closed line below the title of the pull request with the number of rules per outcome. Opened, it SHALL list
the rules in groups: with findings, failed, nothing found, no matching file. Outcomes without a rule SHALL be left out.

#### Scenario: Three rules
- **WHEN** a review of pull request 42 ran DEMO-001 with 2 findings, DEMO-003 without a finding and DEMO-004 without a matching file
- **THEN** the page shows "Rules in this review: 1 with findings · 1 nothing found · 1 no matching file" below the title, and
  nothing about the other rules in the card of the finding

#### Scenario: Opened
- **WHEN** the user opens the line
- **THEN** DEMO-001 stands under "With findings" with "2 findings", DEMO-003 under "Nothing found" and DEMO-004 under "No matching file"

#### Scenario: Next finding
- **WHEN** the line is open and the user goes to the next finding of the same pull request
- **THEN** the line stays open and unchanged

#### Scenario: Older review
- **WHEN** the review was saved before the rules of a review were recorded
- **THEN** the line is not shown

## ADDED Requirements

### Requirement: Own area for the decision
The finding queue SHALL show the decision in a card "Your decision" of its own below the finding, with a free text field of several
lines over the full width and the buttons. The field SHALL say that the text is kept with the decision and is not posted in the
pull request. "Correct and important" and "Correct, but not worth a comment" SHALL be buttons that add their text to the field and
never replace typed text.

#### Scenario: Several lines
- **WHEN** the user types two lines and presses "Skip"
- **THEN** the decision is stored with both lines, and nothing is posted

#### Scenario: Ready-made reason after typed text
- **WHEN** the field holds "Same as in the import." and the user clicks "Correct and important"
- **THEN** the field holds both, each on its own line

#### Scenario: Keys
- **WHEN** the user types "p" in the field, then presses Esc and P
- **THEN** the first p is text, and the finding is posted only by the second one

### Requirement: Typed text goes along to Wrong
"Wrong (false positive) …" SHALL take the text of the decision field over into "Why is this finding wrong?", and Cancel SHALL bring it
back.

#### Scenario: Typed first, then Wrong
- **WHEN** the user types "The caller logs it." and then clicks "Wrong (false positive) …"
- **THEN** "Why is this finding wrong?" holds "The caller logs it." and "Save as false positive" is enabled

#### Scenario: Cancel
- **WHEN** the user cancels
- **THEN** nothing is stored, and the decision field holds the text again
