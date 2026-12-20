# release

## ADDED Requirements

### Requirement: Fixed packages of the base in the image
The image of YAAR Web SHALL upgrade the packages of its base image when it is built, so a fix that Alpine has does not wait for a new base image.

#### Scenario: Base image with a fixed package
- **WHEN** the base image carries a package with a vulnerability that Alpine has fixed in a newer version
- **THEN** the image built by the release carries the newer version and the scan of the release finds nothing for it
