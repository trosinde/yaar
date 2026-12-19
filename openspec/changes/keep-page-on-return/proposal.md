# Proposal: keep-page-on-return

## Why

Owner test of 19.12.2026, two faults while working through findings:

- He opens a finding, follows its link to the browser and comes back: the manager shows "Last run" instead of the finding.
  Each time the window becomes active the projects are read again; the list was emptied and refilled, the project
  drop-down lost its choice for a moment, and the manager took that for a change of project.
- Choosing a finding in the list sometimes jumps to another one. List and finding shared one scroll area; a longer or
  shorter finding moved the list while the mouse button was down, and the table then selected the row that had come
  under the mouse.

## What Changes

- The projects are brought up to date in place; an unchanged project changes nothing on the screen.
- The findings page fills the window; list and finding scroll on their own. A chosen finding starts at its top.
- In every table a click chooses the pressed row only; moving the mouse with the button down selects nothing.
- The screenshots tool checks both faults in a real window.

## Impact

- Capability `manager-review`. Manager core, findings page, tables, `tools/Screenshots`, `docs/design/ui-guideline.md`.
- Docs: not affected – the manual describes both steps as they work now.
