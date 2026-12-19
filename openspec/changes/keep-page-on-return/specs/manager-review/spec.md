## ADDED Requirements

### Requirement: Coming back keeps the page
When the manager window becomes active again, the manager SHALL keep the shown page, the chosen finding and typed text, as long as the current project is unchanged.

#### Scenario: Back from the browser
- **WHEN** the user opens the link of the third finding and returns to the manager
- **THEN** the third finding is still shown, with a comment typed before

#### Scenario: Project changed meanwhile
- **WHEN** another project was added to the project file in the meantime
- **THEN** it is in the drop-down, and the page stays

### Requirement: Choosing a finding is steady
Choosing a finding in the list SHALL show the pressed finding and SHALL NOT move the list; list and finding SHALL scroll on their own.

#### Scenario: Findings of different length
- **WHEN** the user clicks a short finding after a long one
- **THEN** the clicked finding is chosen, shown from its top, and the list stays where it was
