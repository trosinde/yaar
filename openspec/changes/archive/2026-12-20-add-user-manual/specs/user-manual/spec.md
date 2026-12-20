## ADDED Requirements

### Requirement: User manual
The repository SHALL contain a user manual under `docs/manual/` with an index that links every chapter, written for
users without experience: installation and setup step by step, daily use, and troubleshooting with cause and fix.

#### Scenario: Index complete
- **WHEN** a chapter `NN-name.md` exists in `docs/manual/`
- **THEN** `index.md` links it

#### Scenario: Links resolve
- **WHEN** the manual, `README.md`, `docs/README.md` or `docs/development.md` link a relative path
- **THEN** the file or folder exists

#### Scenario: Commands exist
- **WHEN** the manual names a command `yade <command> <sub-command>`
- **THEN** the usage of the command line has it

### Requirement: Manual as PDF
The manual SHALL be built as one HTML in CI for every pull request, and a release SHALL attach it as
`Yade-Manual-<version>.pdf` and include it in the zip.

#### Scenario: Pull request
- **WHEN** CI runs on a pull request
- **THEN** the artifact `manual-html` holds the manual as HTML

#### Scenario: Release
- **WHEN** a version tag is released
- **THEN** the release assets and the zip contain `Yade-Manual-<version>.pdf`
