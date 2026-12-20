# Proposal: polish-tray-menu

## Why
The concept's tray menu has "Go through findings (N)" and "Run review now" (Fat Client section 2, board "Tray menu" with "Open
findings (7)"). The menu has neither, so findings waiting in the tray need three clicks through the window. Gap D1 of the
reconciliation of plan and software (owner, 20.12.2026).

## What Changes
- Tray menu: "Go through findings (N)" below "Open manager" – the queue of the open pull requests with findings waiting in the
  current project; disabled at 0.
- "Run review now": opens "Run review" and starts it with the last filters, like To do; hidden without model access
  (decision 87).
- No new decision; roadmap 11r.

## Capabilities

### New Capabilities
- `manager-tray`: the two review lines of the tray menu.

### Modified Capabilities
None.

## Impact
`TrayViewModel`, `MainViewModel.GoThroughFindings`, `WaitingCounts.FindingPullRequests`, tray menu window (board "Tray menu":
two menu lines in the existing style), manual chapter 4.
