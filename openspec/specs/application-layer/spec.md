# application-layer Specification

## Purpose

The layer `Yaar.Application` between the domain core and the clients: every workflow and its wiring lives here, the clients only read input and show output (decision 43). Introduced by `refactor-application-layer`.

## Requirements

### Requirement: Layers
YAAR SHALL keep three layers: `Yaar.Core` (domain), `Yaar.Application` (workflows and wiring) and clients. A client SHALL
reference only `Yaar.Application` and SHALL NOT build infrastructure such as git, the repository cache, HTTP clients,
model gateways, the Copilot backend or Azure DevOps hosts.

#### Scenario: References checked
- **WHEN** the tests run
- **THEN** `Yaar.Core` references no other YAAR project, `Yaar.Copilot` only `Yaar.Core`, `Yaar.Application` both, and
  `Yaar.Cli` only `Yaar.Application`

#### Scenario: No infrastructure in the command line
- **WHEN** a source file of `Yaar.Cli` creates a `GitRunner`, `RepoCache`, `HttpClient`, `ModelGateway`,
  `CopilotBackend`, `AzureDevOpsHost` or another infrastructure type
- **THEN** the architecture test fails and names the line

### Requirement: Services without a console
The services of `Yaar.Application` SHALL return results as data, report progress of long runs as events, and SHALL NOT
write to a console or ask the user.

#### Scenario: Measurement progress
- **WHEN** a gym measurement runs
- **THEN** the client gets one event per finished run with done, total and the remaining time, and one per pull request
  case and cache message, one at a time and in order

#### Scenario: Stop before any model call
- **WHEN** a measurement is prepared for a missing folder or an unknown rule
- **THEN** the preparation returns the reason and no measurement, and no model source is opened

### Requirement: Same behaviour of the command line
Moving the workflows SHALL NOT change what a command prints or its exit code.

#### Scenario: Existing command-line tests
- **WHEN** `Yaar.Cli.Tests` run unchanged against the refactored command line
- **THEN** they pass
