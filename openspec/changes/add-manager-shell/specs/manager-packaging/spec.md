## Purpose
How the YADE Manager is installed, updated and started, separate from the command line, and how one release carries
both.

## ADDED Requirements

### Requirement: Separate installer
A release SHALL carry the command line and the manager as separate assets: the unchanged zip
`yade-<version>-win-x64.zip` and the manager setup `YadeManager-win-Setup.exe` with its update files. The manager setup
SHALL install per user without admin rights and SHALL NOT install `yade.exe`, assistant skills or PATH entries; the
command-line zip SHALL NOT contain the manager. Both use the same data folder (`%LOCALAPPDATA%\yade` unless set
otherwise).

#### Scenario: Only the manager
- **WHEN** a user installs only `YadeManager-win-Setup.exe`
- **THEN** the manager runs and its setup assistant works without `yade.exe` on the computer

#### Scenario: Both installed
- **WHEN** a user has the command line and the manager
- **THEN** projects, model settings and the stored key are the same in both

#### Scenario: Release assets
- **WHEN** the release workflow runs for a tag
- **THEN** it fails unless the release has the zip, the manager setup, the full package, `RELEASES`,
  `releases.win.json`, `assets.win.json`, the manual, the SBOM and `SHA256SUMS.txt`

### Requirement: Signed
The manager executable and its setup SHALL be signed like `yade.exe`; a regular release without the signing
certificate SHALL fail, a prerelease MAY be unsigned with a warning.

#### Scenario: Regular release without certificate
- **WHEN** a tag without "-" is released and the signing secret is missing
- **THEN** the release workflow stops before publishing

### Requirement: Updates
The installed manager SHALL update itself from the GitHub releases of `trosinde/yade` and SHALL never install without
the question "YADE Manager <new> is available (installed: <old>). Update now? The manager restarts."; after the update
it restarts into the tray. The portable copy and development builds SHALL show "Portable" and never check.

#### Scenario: Update declined
- **WHEN** the user answers "No"
- **THEN** nothing is downloaded and the footer keeps the offer

#### Scenario: Jobs running
- **WHEN** an update is accepted while a job of the manager runs
- **THEN** the manager asks "<n> jobs running – update when they are done?" and installs only after they ended;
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
