# Proposal: add-manager-shell

## Why
The owner wants a Windows fat client for the three main use cases of YADE – set up, train rules, review pull
requests – with training and review optimised for few clicks and the statistics in a reporting area of their own.
The command line and the skills stay as they are. This change is phase 1 of five: the manager itself, its setup
assistant, its settings, its tray and its own installer, so that phases 2 to 5 (review, train, automation, reporting)
only add pages. Source: project document "YADE – Fat Client «YADE Manager»" (18.12.2026) and the UI design
(artifact "YADE Fat Client – durchgängiges UI-Design", boards "Setup", "Settings", "Komponente · Navigation").

## What Changes
- New projects `Yade.Manager.Core` (view models, no WPF, testable on any OS) and `Yade.Manager` (WPF window and tray,
  Windows only), both on `Yade.Application` (decision 43). New test project `Yade.Manager.Tests`.
- Window with the navigation of the design: switch "Work" / "Reporting", project picker, the entries of both areas,
  job button, search (rules and projects in this phase), footer with version and update state. Pages of later phases
  show what comes and when.
- Setup assistant on first start (no models or no project): model source, API key and endpoint, model check with
  GitHub Copilot sign-in, first project. Same checks as `yade setup` and `yade projects add`; no skills, no PATH.
- Settings: projects (add, edit, sync, remove), model sources and key, models and prices, repository cache, about.
- Tray following the owner's MCP tray standard (four icon states, menu window, tooltip, start with Windows).
- Own installer, separate from the command line: Velopack setup `YadeManager-win-Setup.exe`, signed, per user,
  updates from the GitHub releases of `trosinde/yade` following the owner's update standard. The release workflow
  publishes the command-line zip and the manager setup as separate assets of the same release.
- Same data folder as the command line (`%LOCALAPPDATA%\yade`): a project set up in one is there in the other.
- Docs: decisions 48 and 49 (manager replaces decision 20; separate setups, shared data; areas Work and Reporting),
  roadmap (row 11 becomes 11a–11e), concept section 6, manual chapter "The manager".

## Capabilities

### New Capabilities
- `manager-shell`: the manager window, its navigation (Work and Reporting), setup assistant, settings and tray, and
  its place on the application layer.
- `manager-packaging`: the manager's own installer, updates, start with Windows and single instance, and how the
  release carries both the command line and the manager.

### Modified Capabilities
_None._ The command line, its zip and `yade setup` keep their behaviour.

## Impact
- New code only in `src/Yade.Manager.Core`, `src/Yade.Manager`, `tests/Yade.Manager.Tests`; `Yade.Application` gets
  small additions only where the manager needs data the command line printed itself (listed in design D4).
- New package `Velopack` (same version as the owner's MCP managers) for `Yade.Manager` only.
- `.github/workflows/release.yml` gets the manager steps; `build/sbom.slnf` includes the manager projects.
- `Yade.Cli.Tests` unchanged; the zip `yade-<version>-win-x64.zip` unchanged.
