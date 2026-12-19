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
