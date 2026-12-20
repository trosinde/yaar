# manager-packaging Specification

## Purpose

How YAAR is installed, updated and started on a workstation: one installer for the manager, the command line and the
skills, and the zip for pipelines and portable use.

## Requirements

### Requirement: One installer for manager and command line
A release SHALL carry the setup `Yaar-win-Setup.exe` with its update files. It SHALL install, per user and without
admin rights, the manager, `yaar.exe` and the assistant skills in one package with one version, add the installation's
stable folder to the user's PATH and put the skills where OpenCode and GitHub Copilot CLI find them. The zip
`yaar-<version>-win-x64.zip` SHALL stay unchanged for pipelines and portable use.

#### Scenario: Install
- **WHEN** a user runs `Yaar-win-Setup.exe`
- **THEN** the manager starts, a new terminal finds `yaar`, and OpenCode lists the YAAR skills after a restart

#### Scenario: Improve from the manager
- **WHEN** the user clicks "Improve in OpenCode" in an installed manager
- **THEN** the skill calls `yaar` of the same version as the manager

#### Scenario: Uninstall
- **WHEN** the user uninstalls YAAR in the Windows settings
- **THEN** the PATH entry, the start entry and the YAAR skills are removed; the data folder `%LOCALAPPDATA%\yaar` stays

#### Scenario: Release assets
- **WHEN** the release workflow runs for a tag
- **THEN** it fails unless the release has the zip, the setup, the full package, `RELEASES`, `releases.win.json`,
  `assets.win.json`, the manual, the SBOM and `SHA256SUMS.txt`

### Requirement: Shared data folder
The manager and the command line SHALL use the same data folder (`%LOCALAPPDATA%\yaar` unless the `YAAR_*` variables
set otherwise), whether installed by the setup or unpacked from the zip.

#### Scenario: Project from the command line
- **WHEN** a project was added with `yaar projects add`
- **THEN** the manager lists it without further setup

### Requirement: Signed
`YaarManager.exe`, `yaar.exe` and the setup SHALL be signed; a regular release without the signing certificate SHALL
fail, a prerelease MAY be unsigned with a warning.

#### Scenario: Regular release without certificate
- **WHEN** a tag without "-" is released and the signing secret is missing
- **THEN** the release workflow stops before publishing

### Requirement: Updates
The installed copy SHALL update manager, command line and skills together from the GitHub releases of `trosinde/yaar`
and SHALL never install without the question "YAAR <new> is available (installed: <old>). Update now? The manager
restarts."; after the update the manager restarts into the tray. The zip and development builds SHALL show "Portable"
in the manager and never check.

#### Scenario: Update declined
- **WHEN** the user answers "No"
- **THEN** nothing is downloaded and the footer keeps the offer

#### Scenario: Work running
- **WHEN** an update is accepted while a job of the manager or an installed `yaar.exe` runs (for example a review
  started from OpenCode)
- **THEN** the manager asks "<n> runs in progress – update when they are done?" and installs only after they ended;
  "No" cancels the update

### Requirement: Update schedule and channel
The manager SHALL check silently at start and every 6 hours, show the result only in the footer ("v<version> · up to
date", "· Update to <version> available", "· Updates: error"), and offer prereleases only to a prerelease installation.

#### Scenario: Prerelease installed
- **WHEN** version 0.3.0-rc.1 is installed and 0.3.0-rc.2 is released
- **THEN** the footer shows "· Update to 0.3.0-rc.2 available"

### Requirement: Start with Windows and single instance
The installer SHALL switch on "Start with Windows" (per user), starting the manager minimised into the tray. A second
start SHALL bring the running manager to the front instead of starting another one.

#### Scenario: Second start
- **WHEN** the manager runs and the user starts it again
- **THEN** the running window opens and no second tray icon appears
