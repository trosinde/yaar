## MODIFIED Requirements

### Requirement: Shell layout
The manager window SHALL show an activity bar with To do, Review, Train, Reporting and, at the bottom, Settings, each as an icon with its
name; a side bar with the name and only the pages of the chosen area; a header with project picker, search and jobs that is the same on
every page; the page; and a status bar with the current project and its branches, the manager status, the jobs and the version with its
update state. To do SHALL have no side bar. Each area SHALL have exactly one way there.

#### Scenario: Reporting
- **WHEN** the user clicks Reporting in the activity bar
- **THEN** the side bar is headed "Reporting", shows only the reports, and the Reporting icon is marked active

#### Scenario: To do
- **WHEN** the user clicks "To do" in the activity bar
- **THEN** the page uses the whole width next to the activity bar, and project, search and jobs stand where they were

#### Scenario: Settings
- **WHEN** the user clicks the gear
- **THEN** the side bar heading says "SETTINGS", the navigation shows the setup assistant and below it the sections, and the
  gear is marked active
