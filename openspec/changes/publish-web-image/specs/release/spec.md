# release

## ADDED Requirements

### Requirement: YAAR Web in every release
Every release SHALL publish the image `ghcr.io/trosinde/yaar-web:<version>` and SHALL carry `yaar-web-<version>-compose.yml`,
`yaar-web-<version>-image.tar.gz` and `yaar-web-<version>-sbom.cdx.json`, listed in `SHA256SUMS.txt`. The Compose file SHALL name the image by version
and digest.

#### Scenario: Release with image
- **WHEN** the tag `v0.1.0-rc11` is released
- **THEN** the release has the three files, the Compose file names `ghcr.io/trosinde/yaar-web:0.1.0-rc11@sha256:…`, and the registry has this image

### Requirement: No release without its image
A release SHALL stay a draft until the image was started, scanned, published and started again from the files of the release.

#### Scenario: Image does not start
- **WHEN** the container does not become healthy in the release workflow
- **THEN** nothing is pushed to the registry and the release stays a draft that the update check of the manager does not see

#### Scenario: Vulnerable package
- **WHEN** the scan finds a vulnerability of severity high or critical for which a fix exists
- **THEN** nothing is pushed to the registry and the release stays a draft
