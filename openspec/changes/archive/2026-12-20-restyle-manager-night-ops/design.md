# Design: restyle-manager-night-ops

## Context
The manager uses `Themes/Light.xaml` or `Themes/Dark.xaml` by the Windows app mode, a 260 px side bar with a
Work | Reporting switch, and a few colour literals in views. The design canvas "YAAR Fat Client – durchgängiges
UI-Design" holds the chosen direction on page "4 · Night Ops · alle Screens" (23 boards, synthetic data).

## Decisions

### D1 Tokens as the single source
`docs/design/tokens.json` holds colours, fonts, font sizes, radii and tray colours. `Themes/Dark.xaml` is written from
it and must stay equal; views use brushes by key (`DynamicResource`), fonts by key (`StaticResource`). A change that
needs a new colour or size adds it to the tokens and the guideline first.

### D2 Dark only
Night Ops is a dark design; a light variant would double every check and was not asked for. `Theme` (registry read of
the app mode) and `Light.xaml` are removed. Decision 65 replaces "light and dark" of the manager decisions.

### D3 Windows fonts with the roles of the design
The canvas uses Space Grotesk, Inter and JetBrains Mono. The manager ships no fonts (no new third-party files in the
setup): Segoe UI Variable Display for headings, Segoe UI Variable Text for text, Cascadia Mono for ids and numbers,
Segoe Fluent Icons for icons.

### D4 Shell
Columns: activity bar 52 px (logo tile, Work, Reporting, Settings at the bottom), side bar 248 px (area heading,
project picker, search, navigation, setup assistant), page. Row 2: status bar 26 px. The view model stays: the
activity bar uses `ShowAreaCommand` and `NavigateCommand("settings")`, active states come from `IsWork`,
`IsReporting` and `PageKey`; the status bar shows `Picker.Current.Name`, `Status.Text`, `JobsText` and
`Updates.Footer`.

### D5 The fixed test
`DesignGuidelineTests` reads files only (XAML as XML, tokens as JSON, the guideline as text), so it runs in
`Yaar.Manager.Tests` without a window and on any OS. One theory case per XAML file, so a failing pull request names
the screen and the line. Colour properties are Background, Foreground, BorderBrush, Fill, Stroke, CaretBrush, Color,
SelectionBrush, OpacityMask and their `TextElement.` forms; only `Transparent` and `{x:Null}` are allowed as
literals. Pages are the views of the guideline's screen list whose board does not start with "part:" or
"component:".

### D6 Tray
The tray standard allows an own tile colour per manager. YAAR takes the accent `#C6F36B` with a dark glyph (white on
the light accent would fail contrast); grey tile with a white glyph when stopped; dots unchanged.

## Risks
- WPF rendering of the new shell is checked by CI build and screenshots only; the look on a real Windows machine is
  for the owner (task 6.2).
