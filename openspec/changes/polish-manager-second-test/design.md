# Design: polish-manager-second-test

## D1 Templates, not colours
The Aero templates of WPF paint hard-coded light brushes (hover, pressed, the drop-down's list, the tab's page), so
setting `Background` is not enough. `Themes/Controls.xaml` holds one implicit style with a template per control and is
merged into `Styles.xaml`, so the manager and the screenshots tool get it without further entries. Icons (chevron, check,
calendar) are paths in token colours. Text inside follows the control's `Foreground`: each `ContentPresenter` that needs it
overrides the app-wide `TextBlock` style, as the button already does. Parts of the calendar get their styles by property
(`CalendarDayButtonStyle`, …) because WPF hands them over that way and drops the implicit ones.

## D2 Title bar stays with Windows
`DwmSetWindowAttribute` gives the Windows title bar the token colours. An own title bar (`WindowChrome`) would have to
rebuild snap layouts, the system menu and the window buttons for the same look. Windows 10 does not know the colour
attributes and shows its dark title bar.

## D3 Height of tables
Pages scroll as a whole. A table without limit grows with the page; a long list next to buttons that must stay visible
(model check, prices, findings) gets `MaxHeight` = height of the page area − what stands around it (converter
`Remaining`, at least 240 px). `DataGrid` swallows the mouse wheel even when it cannot scroll, so a class handler passes
the wheel on to the page then; the open list of a drop-down in a column header keeps it.

## D4 Long reads as jobs
`BusyViewModel.LoadAsJob` runs the load through `JobRegistry` and keeps the rule of `LoadLatest` (an overtaken result is
dropped). A failed job shows its reason on the page and in the jobs list. `MainViewModel` keeps the page while its job
runs. Local reads (rules, saved reviews, cached costs) and the single request for the open pull requests stay background
loads, so the jobs list holds only what takes time.

## D5 History of all rules in two commands
`git log --name-only --diff-filter=A` and `git log --name-only -G '^status: *released'` over the rules folder list the files
per commit; the oldest entry per file is the date. `--no-renames` keeps a moved rule "created" at its new place, as the
command per file did. Measured on a synthetic repository (60 rules, 461 commits, Linux): 3.09 s → 0.12 s, same dates.

## D6 Gym models on the gym page
`GymModelSettingsViewModel` edits `gym.models` and `defaultModel` through `RuleConfigFile.Save`, the same path as the
project settings (checked with the reader of every command, then committed). A saved model that the sources do not offer
stays in the list, ticked and marked, so a save never drops it unseen. The number of models is the number of ticks.
