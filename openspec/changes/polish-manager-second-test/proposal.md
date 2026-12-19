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
- **Contrast** (general, from the note on the status pills): frames of inputs and buttons, pills and hints stand out from the
  page; `tokens.json` lists the colour pairs with their least ratio and the test calculates them.
- **Status and severity** in colour everywhere: filled current status in the rule detail, status pills in tables, severity
  squares instead of emoji that WPF draws in grey. Links in code and Markdown in the accent instead of dark blue.
- **Table headers** show their filters and "select all" again (they showed "System.Windows.Controls…"); main columns have a
  least width, cut text a tooltip.
- **Tables** have no fixed height any more: short ones grow with the page, long ones fill the window; the mouse wheel over
  a table scrolls the page when the table itself cannot scroll.
- **Gym page and Settings › Models and prices**: card "Models" with the gym models, their number and the default model; "Choose models" lists the models by
  itself, "Save models" writes and commits `yade.json` (decision 69).
- **Settings** are an area of their own behind the gear, with the setup assistant on top and the sections in the side bar;
  the second "Settings" in Work and the link at the bottom of the side bar are gone (decision 70).
- **Findings**: the button "Open PR #42 in Azure DevOps" (key O) stands next to each finding and opens the pull request at
  the finding's file; it replaces the small link above the title, which the owner did not see.
- **Long reads are jobs** (decision 68): costs, quality report, review coverage, comment threads and the scan for new rules
  run as jobs with step, ring, Stop where possible and a link back; coming back shows the running page, not a second job.
- **Costs read faster**: two git commands for the history of all rules instead of two per rule.
- **Guideline and test**: the guideline says both rules; `DesignGuidelineTests` fails for a standard control without a
  template and for a table with a fixed height.

## Impact

- Capabilities `ui-design`, `manager-progress`, `manager-train`, `manager-review`, `manager-reporting` (deltas). Core `RuleHistory`,
  application `CostService`, manager core and views, `tools/Screenshots` (pictures of the open controls as artifact).
  Decisions 68 to 70. Manual chapters 03, 04, 05, 07, 08, 10, 11.
- Boards: "4 · Night Ops · alle Screens" – Train · gym, Rule detail, Setup · step 3, Review · run review, Reporting.
- Not in this change: the question boxes of Windows ("Measure 3 rules …?") stay system dialogs.
