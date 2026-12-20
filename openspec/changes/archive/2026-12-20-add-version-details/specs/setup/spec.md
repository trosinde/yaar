## ADDED Requirements

### Requirement: Version with commit and file
`yaar --version` SHALL print the version, the short commit when known, the time of the running file and its path.

#### Scenario: Local build
- **WHEN** a build from a git checkout runs `yaar --version`
- **THEN** it prints `yaar 0.0.0-dev+<7 hex> (built <yyyy-MM-dd HH:mm>, <path of the exe>)`
