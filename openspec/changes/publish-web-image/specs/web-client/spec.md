# web-client

## ADDED Requirements

### Requirement: Start from a release
An operator SHALL be able to start and update YAAR Web with the files of a release, without the source code. An update SHALL keep the volume with
users, projects, keys and certificate.

#### Scenario: Server reaches the registry
- **WHEN** the operator runs `docker compose -f yaar-web-<version>-compose.yml up -d`
- **THEN** Docker fetches exactly the image of this release and `/health` answers `ok`

#### Scenario: Server does not reach the registry
- **WHEN** the operator loads `yaar-web-<version>-image.tar.gz` with `docker load`, sets `YAAR_WEB_IMAGE` to the name with this version and starts the
  same Compose file
- **THEN** YAAR Web starts without asking the registry

#### Scenario: Update
- **WHEN** YAAR Web ran from source or from an older release and the operator starts the Compose file of a newer one
- **THEN** users, projects and the certificate are still there

### Requirement: Version on the page
YAAR Web SHALL show the full version of its release, with the part after "-".

#### Scenario: Release candidate
- **WHEN** the image of `v0.1.0-rc11` runs
- **THEN** the page shows `0.1.0-rc11`
