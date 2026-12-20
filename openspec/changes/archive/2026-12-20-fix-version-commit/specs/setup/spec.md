## ADDED Requirements

### Requirement: Every build from a git checkout carries its commit
The build SHALL append the commit of the checkout to the informational version, independent of the .NET SDK's Source
Link support, and SHALL still succeed without git.

#### Scenario: Local build
- **WHEN** the owner builds from a git checkout and runs `yade --version`
- **THEN** it prints `yade 0.0.0-dev+<7 hex>` with the commit of `git log -1`

#### Scenario: No git
- **WHEN** the source is built where git is missing or outside a checkout
- **THEN** the build succeeds and `yade --version` prints the version without a commit
