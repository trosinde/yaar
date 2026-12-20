# ui-design Specification

## Purpose
The look of every YAAR user interface: the "Night Ops" guideline (`docs/design/ui-guideline.md`, decision 65) with the
tokens of `docs/design/tokens.json`, binding for every change, and the fixed test that checks every screen of the
manager in every pull request. Introduced by `restyle-manager-night-ops`.

## Requirements

### Requirement: Night Ops guideline for every screen
Every user interface of YAAR SHALL follow `docs/design/ui-guideline.md` ("Night Ops", decision 65) with the tokens of
`docs/design/tokens.json`. A change that adds or changes a screen SHALL name the board of the design canvas it follows
and SHALL change guideline and tokens in the same pull request when it needs something they do not have.

#### Scenario: New page
- **WHEN** a change adds a page to the manager
- **THEN** the page uses only token brushes, the fonts UiFont, HeadingFont, MonoFont and IconFont, sizes and radii
  from the scales, starts with a `PageTitle`, and is listed in section 7 of the guideline

#### Scenario: New colour needed
- **WHEN** a screen needs a colour that is not a token
- **THEN** the same pull request adds it to `tokens.json`, `Themes/Dark.xaml` and the guideline

### Requirement: Dark Night Ops colours only
The manager SHALL use `Themes/Dark.xaml` as its only colour dictionary, equal to the colours of `tokens.json`, and
SHALL NOT switch colours with the Windows app mode.

#### Scenario: Windows in light mode
- **WHEN** the manager starts while Windows apps use the light mode
- **THEN** the window shows the Night Ops colours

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

### Requirement: Fixed guideline test in every pull request
`DesignGuidelineTests` SHALL check every XAML file of the manager in every CI run against section 8 of the guideline:
tokens, fonts, colour literals in XAML and C#, font sizes, corner radii, emoji, the screen list, page titles, tray
colours and the screenshot theme. CI SHALL run it as its own step "UI guideline (all screens)".

#### Scenario: Colour literal in a view
- **WHEN** a pull request sets `Foreground="#067647"` in a view
- **THEN** the test case of that view fails and names the file, the line and the property

#### Scenario: Unlisted screen
- **WHEN** a pull request adds `Views/NewThingView.xaml` without listing it in the guideline
- **THEN** `Every_screen_is_listed_in_the_guideline` fails and names the file

#### Scenario: Colour literal in a control
- **WHEN** a pull request draws with `Color.FromArgb(0x40, 0xE5, 0x48, 0x4D)` in `Views/CodeView.cs`
- **THEN** `Code_behind_and_controls_take_colours_from_the_tokens` fails and names the file and the line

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

### Requirement: Anthracite surfaces
The surfaces of the user interface SHALL be neutral anthracite greys: the page lighter than the side bar, cards lighter than the page,
inputs and code darker than both. The accent SHALL stay `#C6F36B`.

#### Scenario: Page and card
- **WHEN** the manager shows a page with a card
- **THEN** the page has `#282B30` and the card `#30343A`, and every contrast pair of `tokens.json` holds

### Requirement: Readable on every surface
Every text colour SHALL have at least 4.5 : 1 on every surface, also under the mouse and on the selected row; severity marks and the
frames of buttons and inputs SHALL have at least 3 : 1. The tests SHALL calculate it from `tokens.json` and SHALL fail for a text colour
that is not measured on a surface. Syntax colours of code SHALL have at least 4.5 : 1 on the marked line.

#### Scenario: New text colour
- **WHEN** a pull request adds a text colour without its pairs
- **THEN** the test names the missing pairs

#### Scenario: Dark blue keyword on the marked line
- **WHEN** a finding marks a line with a keyword that the highlighting paints dark blue
- **THEN** the keyword is a light blue with at least 4.5 : 1 on the red ground
