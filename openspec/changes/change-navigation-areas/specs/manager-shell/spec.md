## ADDED Requirements

### Requirement: Areas of the window
The window SHALL have the areas "To do", "Review" (Open pull requests, Last run), "Train" (Rules, Gym, New rules), "Reporting" and
"Settings". An area SHALL open its last page, also after a restart, and the first time its first page. The manager SHALL start on the last
page of To do, Review or Train. Pages below a page, such as a rule or the findings of a pull request, SHALL keep area and entry marked.
This replaces the requirement "Two areas".

#### Scenario: Back to training
- **WHEN** the user was in the gym, opens Review and then clicks Train
- **THEN** the gym opens

#### Scenario: First time
- **WHEN** the user clicks Train for the first time
- **THEN** "Rules" opens

### Requirement: Numbers in the navigation
Review SHALL show the number of findings waiting for a decision, Train the number of rules waiting for their next step, To do the sum of
both; 0 SHALL show no number. The numbers SHALL come from what the pages read and SHALL NOT cause a request per click.

#### Scenario: Finding decided
- **WHEN** 7 findings wait and the user posts one
- **THEN** Review shows 6

#### Scenario: Other project
- **WHEN** the user chooses another project
- **THEN** the numbers of the project before disappear at once, also when one of its pages answers late

### Requirement: Areas can be left out
Areas and the blocks of "To do" SHALL come from one list. An area that is not visible there SHALL appear neither in the activity bar nor on
"To do", and its things SHALL NOT be counted.

#### Scenario: Every area visible
- **WHEN** nothing is hidden, as today
- **THEN** all five areas and both blocks of "To do" are shown
