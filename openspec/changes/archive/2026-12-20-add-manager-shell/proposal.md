# Proposal: add-manager-shell

## Why
The owner wants a Windows fat client for the three main use cases of YAAR – set up, train rules, review pull
requests – with training and review optimised for few clicks and the statistics in a reporting area of their own.
The command line and the skills stay as they are. This change is phase 1 of five: the manager itself, its setup
assistant, its settings, its tray and its own installer, so that phases 2 to 5 (review, train, automation, reporting)
only add pages. Source: project document "YAAR – Fat Client «YAAR Manager»" (18.12.2026) and the UI design
(artifact "YAAR Fat Client – durchgängiges UI-Design", boards "Setup", "Settings", "Komponente · Navigation").

## What Changes
- New projects `Yaar.Manager.Core` (view models, no WPF, testable on any OS) and `Yaar.Manager` (WPF window and tray,
  Windows only), both on `Yaar.Application` (decision 43). New test project `Yaar.Manager.Tests`.
- Window with the navigation of the design: switch "Work" / "Reporting", project picker, the entries of both areas,
  job button, search (rules and projects in this phase), footer with version and update state. Pages of later phases
  show what comes and when.
- Setup assistant on first start (no models or no project): model source, API key and endpoint, model check with
  GitHub Copilot sign-in, first project. Same checks as `yaar setup` and `yaar projects add`; no skills, no PATH.
- Settings: projects (add, edit, sync, remove), model sources and key, models and prices, repository cache, about.
- Tray following the owner's MCP tray standard (four icon states, menu window, tooltip, start with Windows).
- One installer for the workstation: Velopack setup `Yaar-win-Setup.exe` with the manager, `yaar.exe` and the
  assistant skills in one package and one version, signed, per user; it adds `yaar` to the PATH and installs the
  skills, so "Improve in OpenCode" and the other skills work next to the manager. Updates for all of it come through
  the manager following the owner's update standard. The zip `yaar-<version>-win-x64.zip` stays unchanged for
  pipelines and portable use.
- Same data folder as the command line (`%LOCALAPPDATA%\yaar`): a project set up in one is there in the other.
- Docs: decisions 48 and 49 (manager replaces decision 20; one installer for manager, command line and skills, zip
  for pipelines, shared data; areas Work and Reporting), installation chapter of the manual,
  roadmap (row 11 becomes 11a–11e), concept section 6, manual chapter "The manager".

## Capabilities

### New Capabilities
- `manager-shell`: the manager window, its navigation (Work and Reporting), setup assistant, settings and tray, and
  its place on the application layer.
- `manager-packaging`: the workstation installer for manager, command line and skills, its updates, start with
  Windows and single instance, and the zip for pipelines.

### Modified Capabilities
_None._ The command line, its zip and `yaar setup` keep their behaviour; with the installer, `yaar setup` still sets
model source, key and first project (skills and PATH are already done).

## Impact
- New code only in `src/Yaar.Manager.Core`, `src/Yaar.Manager`, `tests/Yaar.Manager.Tests`; `Yaar.Application` gets
  small additions only where the manager needs data the command line printed itself (listed in design D4).
- New package `Velopack` (same version as the owner's MCP managers) for `Yaar.Manager` only.
- `.github/workflows/release.yml` gets the manager steps; `build/sbom.slnf` includes the manager projects.
- `Yaar.Cli.Tests` unchanged; the zip `yaar-<version>-win-x64.zip` unchanged; the manual's installation chapter names
  the setup for workstations and the zip for pipelines.
