## ADDED Requirements

### Requirement: Standard controls in Night Ops
Every standard control a view uses SHALL have its own template in `Themes/Controls.xaml` or `Themes/Styles.xaml` with
token brushes, including open lists, calendars, scroll bars and tooltips. `DesignGuidelineTests` SHALL fail for a control
without one.

#### Scenario: Open drop-down
- **WHEN** the user opens the category on Run review
- **THEN** the list has a dark surface, light text, a marked entry under the mouse and the chosen entry in the accent

#### Scenario: New control without template
- **WHEN** a pull request adds a `Slider` to a view and no template for it
- **THEN** `Every_standard_control_has_a_night_ops_template` fails and names the control and the file

### Requirement: Title bar in the window's colours
The main window SHALL show its title bar in the token colours on Windows 11 and in the dark Windows look on Windows 10.

#### Scenario: Windows 11
- **WHEN** the manager opens on Windows 11 in light mode
- **THEN** the title bar has the colour `WindowBgBrush` and its text `SubtleTextBrush`

### Requirement: Tables use the window
A table SHALL NOT have a fixed height: it grows with the page or fills the window.

#### Scenario: Model check on a large window
- **WHEN** the model check lists 31 models in a maximised window
- **THEN** the table reaches down to the buttons "Back" and "Next" at the lower edge of the window

### Requirement: Measured contrast
`tokens.json` SHALL list the colour pairs of the user interface with their least contrast (4.5 : 1 for text, 3 : 1 for severity
marks and input frames), and `DesignGuidelineTests` SHALL calculate every pair.

#### Scenario: Colour changed
- **WHEN** a pull request changes `InfoBgBrush` so that `InfoFgBrush` on it falls below 4.5 : 1
- **THEN** the test fails and names the pair and its ratio

### Requirement: Status and severity in colour
A rule's status and a severity SHALL be shown in their token colour together with the word, in tables as well.

#### Scenario: Status ladder
- **WHEN** a rule in observe is opened
- **THEN** "✓ draft" is marked as passed, "observe" is filled, "released" and "deprecated" have only an outline

## MODIFIED Requirements

### Requirement: Shell layout
The manager window SHALL show an activity bar with Work, Reporting and, at the bottom, Settings, a side bar with the area
heading, project picker, search and the navigation of the area, the page, and a status bar with the current project, the
manager status, the jobs and the version with its update state. Each area SHALL have exactly one way there.

#### Scenario: Reporting
- **WHEN** the user clicks Reporting in the activity bar
- **THEN** the side bar heading says "REPORTING", the navigation shows the reports and the Reporting icon is marked active

#### Scenario: Settings
- **WHEN** the user clicks the gear
- **THEN** the side bar heading says "SETTINGS", the navigation shows the setup assistant and below it the sections, and the
  gear is marked active
