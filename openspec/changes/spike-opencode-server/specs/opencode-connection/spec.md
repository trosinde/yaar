## ADDED Requirements

### Requirement: Connection to OpenCode is proven before it is built
Product code that talks to an OpenCode server SHALL only be written after `docs/spikes/opencode-server.md` answers all its questions and the owner has confirmed the decision. The spike SHALL use synthetic data only and SHALL NOT change manager, command line or setup.

#### Scenario: An answer is missing
- **WHEN** a question of the report is still marked "open"
- **THEN** no change that connects the manager to OpenCode is proposed

#### Scenario: No-go
- **WHEN** the report ends with no-go
- **THEN** "Improve in OpenCode" stays as it is, and only the settings for opening OpenCode follow
