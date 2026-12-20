# manager-packaging

## MODIFIED Requirements

### Requirement: One installer for manager and command line
A release SHALL carry the setup `YaarManager-win-Setup.exe` with its update files. It SHALL install, per user and without
admin rights, the manager, `yaar.exe` and the assistant skills in one package with one version, add the installation's
stable folder to the user's PATH and put the skills where OpenCode and GitHub Copilot CLI find them. The zip
`yaar-<version>-win-x64.zip` SHALL stay unchanged for pipelines and portable use. The program folder SHALL never be the data
folder, because install and uninstall empty it.

#### Scenario: Install
- **WHEN** a user runs `YaarManager-win-Setup.exe`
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

## ADDED Requirements

### Requirement: Update from YADE
An installed YADE SHALL be able to update itself to YAAR. At the first start YAAR SHALL take over the projects, cloned rule
folders, settings, stored keys, reviews, statistics and measurements from `%LOCALAPPDATA%\yade`, the entry "Start with Windows"
and the scheduled run. Data YAAR already has SHALL win; what cannot be moved SHALL stay, be named in the diagnostic log and be
tried again at the next start.

#### Scenario: Data of YADE
- **WHEN** YAAR starts and only `%LOCALAPPDATA%\yade` has a `projects.json`
- **THEN** the same projects are shown, and those with a rule folder cloned by YADE point to it below `%LOCALAPPDATA%\yaar`

#### Scenario: YAAR has its own data
- **WHEN** both folders hold a `manager.json`
- **THEN** the one of YAAR is used and the other one stays where it is

### Requirement: Rule repositories from the time of YADE
A rule repository with `yade.json` and without `yaar.json` SHALL be read and written through `yade.json`. The branch `yaar-stats`
SHALL start with the records of `yade-stats` when that branch exists. Comments and wiki pages of YADE SHALL be recognised as
YAAR's own.

#### Scenario: Settings file not renamed
- **WHEN** the default model is changed in a repository that has only `yade.json`
- **THEN** `yade.json` holds the new value and no `yaar.json` is created

#### Scenario: First statistics after the rename
- **WHEN** a repository has `yade-stats` with one record and YAAR collects another
- **THEN** `yaar-stats` holds both and `yade-stats` is unchanged
