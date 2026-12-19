# Proposal: polish-manager-second-test

## Why

Second owner test of the manager in Night Ops (19.12.2026). Drop-downs, text boxes, tabs, check boxes, date pickers,
scroll bars and the title bar were still light: the styles set colours, but the Windows templates of these controls
ignore them, so light text stood on white. The model check scrolled in a 320 px table on an almost empty screen. The
owner did not find where to choose the gym models and the default model (Settings › Projects › Edit, below the Save
button, behind "List models"). "Reading costs …" ran for a long time outside the jobs, and the first read was slow.

## What Changes

- **Controls**: own Night Ops templates for every standard control the views use (`Themes/Controls.xaml`): text and
  password box, drop-down with its list, check box, radio button, tabs, expander, list, progress bar, scroll bar, tooltip,
  date picker and calendar.
- **Title bar** in the colours of the window (Windows 11; the dark Windows title bar on Windows 10).
- **Tables** have no fixed height any more: short ones grow with the page, long ones fill the window; the mouse wheel over
  a table scrolls the page when the table itself cannot scroll.
- **Gym page**: card "Models" with the gym models, their number and the default model; "Choose models" lists the models by
  itself, "Save models" writes and commits `yade.json` (decision 69).
- **Long reads are jobs** (decision 68): costs, quality report, review coverage, comment threads and the scan for new rules
  run as jobs with step, ring, Stop where possible and a link back; coming back shows the running page, not a second job.
- **Costs read faster**: two git commands for the history of all rules instead of two per rule.
- **Guideline and test**: the guideline says both rules; `DesignGuidelineTests` fails for a standard control without a
  template and for a table with a fixed height.

## Impact

- Capabilities `ui-design`, `manager-progress`, `manager-train`, `manager-reporting` (deltas). Core `RuleHistory`,
  application `CostService`, manager core and views, `tools/Screenshots` (pictures of the open controls as artifact).
  Decisions 68 and 69. Manual chapters 04, 05, 07, 10, 11.
- Boards: "4 · Night Ops · alle Screens" – Train · gym, Rule detail, Setup · step 3, Review · run review, Reporting.
- Not in this change: the question boxes of Windows ("Measure 3 rules …?") stay system dialogs.
