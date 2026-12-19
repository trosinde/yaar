# ui-design Specification

## Purpose
The look of every YADE user interface: the "Night Ops" guideline (`docs/design/ui-guideline.md`, decision 65) with the
tokens of `docs/design/tokens.json`, binding for every change, and the fixed test that checks every screen of the
manager in every pull request. Introduced by `restyle-manager-night-ops`.

## Requirements

### Requirement: Night Ops guideline for every screen
Every user interface of YADE SHALL follow `docs/design/ui-guideline.md` ("Night Ops", decision 65) with the tokens of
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
The manager window SHALL show an activity bar with Work, Reporting and Settings, a side bar with the area heading,
project picker, search and navigation, the page, and a status bar with the current project, the manager status, the
jobs and the version with its update state.

#### Scenario: Reporting
- **WHEN** the user clicks Reporting in the activity bar
- **THEN** the side bar heading says "REPORTING", the navigation shows the three reports and the Reporting icon is
  marked active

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
