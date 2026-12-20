# Proposal: polish-manager-first-use

## Why

The owner tested the YADE Manager end to end for the first time on 19.12.2026 (rule repository with many rules, Azure
DevOps project, GitHub Copilot). He found errors (OpenCode Desktop not found, run review gone after another page,
check box not clickable, examples missing in the wiki, cut-off buttons, running jobs dropping out of the jobs list) and
places where the window is hard to understand (six buttons on the rules page, unlabelled filters, sorting not visible,
navigation groups, settings without explanation). He also asked for timing lines in the log to find what makes
navigation slow with many rules. Source: concept document "YADE Manager – Feedback aus dem ersten Test" (project
documents), points A1–I2.

## What Changes

- **OpenCode Desktop** is found by the registered `opencode://` link, by every program name that contains "opencode"
  (per user, per machine, 32- and 64-bit view) and by the program folder under `%LOCALAPPDATA%\Programs`; when it is
  missing the manager says where it looked and what to do.
- **Update wiki** (was "Publish wiki") writes the examples of every rule first and commits the rule files whose examples
  changed together with the wiki folder and `yade.json` (decision 59, extends decision 58). The result names every rule
  without examples and the reason.
- **Rules page**: three buttons instead of six – Refresh (fetch, fast-forward when possible, validate, read again),
  Update wiki, Measure untested (only when there is something to measure); Push only while local commits are not pushed.
  Every button has a tooltip; every filter has a label.
- **Rule detail**: the tab "Examples and wiki" shows the page as it is published, a link to it in Azure DevOps and a note
  when the rule has no examples.
- **Gym**: an overview of the last measurement of every rule from the rule repository, each rule a link.
- **Run review** stays while it runs: a bar over every page leads back; a job in the jobs list links to its page; one run
  at a time per project.
- **Open pull requests**: one-click check boxes with "select all" (the shared read-only grid style locked the old
  column), "Review 2 selected …", a column "Created" with the age.
- **Run review**: the pull request number is a link to its findings.
- **Tables**: sorting is visible (hand cursor, hover, tooltip, arrow on the sorted column).
- **Jobs list**: running jobs first, newest first, the list scrolls; a finished job no longer shows its last step.
- **Layout**: the job row had a fixed height of 30 px and cut the 32 px button.
- **Navigation**: group headings set apart, entries indented, settings below a line, Ctrl+K as a key badge.
- **First start without project**: every work page offers "Set up a project".
- **Settings**: the project form closes after saving and selects the project ("Close form" is now "Cancel"); the
  Copilot sign-in result stays next to the button; notifications and repository cache explain themselves.
- **Performance log**: one "perf" line per page load (read and apply time, number of rows), per navigation and per
  drawing on the UI thread (with the number of table rows).

## Impact

- Capability `manager-ux` (new delta). Application: `AssistantService`, `RuleDocsService.PublishWiki`
  (`WikiPublishResult.Examples`). Manager core and views. Decision 59. Manual chapters 04–08, 12, 13.
- Not in this change (stay open, see tasks): filters inside the column headers, cached pages and paging for very many
  rules (needs the new perf lines first), choosing gym models in the setup assistant, a manual OpenCode path.
