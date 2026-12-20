## ADDED Requirements

### Requirement: Notice of a newer release
YAAR Web SHALL check once a day for the newest release of YAAR that carries YAAR Web, and SHALL show server admins – and
nobody else – when it is newer than the running version: a line "Update: <version>" in the status bar and a card on Admin ›
Server with version, date, a link to the release notes and the update steps. Prereleases SHALL be offered only while the
running version is a prerelease. YAAR Web SHALL NOT update itself and SHALL NOT need access to the Docker host for this.

#### Scenario: Newer release
- **WHEN** the running version is `0.1.0-rc13` and the newest release is `0.1.0-rc14`
- **THEN** a server admin sees "Update: 0.1.0-rc14" in the status bar and the card "Update available" on Admin › Server

#### Scenario: Not for others
- **WHEN** a project admin or a reviewer signs in on the same server
- **THEN** neither the status bar line nor the card is shown

#### Scenario: Stable running version
- **WHEN** the running version is `0.2.0` and only a prerelease `0.3.0-rc1` is newer
- **THEN** no update is shown

### Requirement: Backup and update commands to copy
The card SHALL show, in the order of the manual and each with a copy button: the download of the Compose file of the new
version, `down` of the old Compose file, the backup of the volume `yaar_yaar-data` with YAAR Web stopped, and `up -d` of the
new Compose file; below "Without access to ghcr.io" the download of the image file and `SHA256SUMS.txt`, the checksum check,
`docker load` and the line for `YAAR_WEB_IMAGE`. The commands SHALL name the real versions and never contain `down -v`.

#### Scenario: Commands
- **WHEN** a server admin opens the card for `0.1.0-rc14` on a server running `0.1.0-rc13`
- **THEN** the backup comes after `down` of `yaar-web-0.1.0-rc13-compose.yml` and before `up -d` of
  `yaar-web-0.1.0-rc14-compose.yml`

### Requirement: Update check can be off or blocked
`YAAR_UPDATE_CHECK=false` SHALL switch the check off. A check that fails SHALL change nothing else, SHALL be tried again the
next day, and Admin › Server SHALL say "Could not check for updates – see the releases" with the link; when off it SHALL say
"Update check is off".

#### Scenario: Blocked network
- **WHEN** the container cannot reach GitHub
- **THEN** the pages work as before and Admin › Server shows "Could not check for updates – see the releases"
