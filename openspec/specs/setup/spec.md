# setup Specification

## Purpose

The first setup: model source with the endpoint from the host, key, model check and the first project. Introduced by `add-setup-endpoint-check`.

## Requirements

### Requirement: Endpoint from the host
The model endpoint SHALL accept the host alone and SHALL reduce known vendor paths to the OpenAI-format `/v1`.

#### Scenario: Host alone
- **WHEN** `https://llm.example.local` is entered
- **THEN** the stored endpoint is `https://llm.example.local/v1`

#### Scenario: Pasted vendor path
- **WHEN** `https://llm.example.local/anthropic` is entered
- **THEN** the stored endpoint is `https://llm.example.local/v1`

### Requirement: Model check in setup
`yaar setup` SHALL send every listed model a tiny request and SHALL print per model OK or FAIL with the reason and the
number of available models.

#### Scenario: One model fails
- **WHEN** model-a answers and model-b returns 404
- **THEN** setup prints `model-a  OK`, `model-b  FAIL` and `1 of 2 models available.`

#### Scenario: Name cannot be resolved
- **WHEN** the endpoint host cannot be resolved
- **THEN** setup says the host name cannot be resolved (DNS) and that the company network or VPN is the usual cause

### Requirement: First project with the dialogue
`yaar setup` SHALL add the first project with the guided dialogue of `yaar projects add`.

#### Scenario: First project
- **WHEN** no project exists and a name is given
- **THEN** the dialogue asks repository, target branch, rule repository and branch, and saves after the summary

### Requirement: Version with commit and file
`yaar --version` SHALL print the version, the short commit when known, the time of the running file and its path.

#### Scenario: Local build
- **WHEN** a build from a git checkout runs `yaar --version`
- **THEN** it prints `yaar 0.0.0-dev+<7 hex> (built <yyyy-MM-dd HH:mm>, <path of the exe>)`

### Requirement: Renamed skills are removed
`yaar setup` SHALL remove skill folders of earlier versions that were renamed.

#### Scenario: Old rule development skill
- **WHEN** `~/.agents/skills/yaar-develop` exists and `yaar setup` runs
- **THEN** the folder is removed, `yaar-improve` is installed and the output names `yaar-develop`

### Requirement: Every build from a git checkout carries its commit
The build SHALL append the commit of the checkout to the informational version, independent of the .NET SDK's Source
Link support, and SHALL still succeed without git.

#### Scenario: Local build
- **WHEN** the owner builds from a git checkout and runs `yaar --version`
- **THEN** it prints `yaar 0.0.0-dev+<7 hex>` with the commit of `git log -1`

#### Scenario: No git
- **WHEN** the source is built where git is missing or outside a checkout
- **THEN** the build succeeds and `yaar --version` prints the version without a commit

### Requirement: Changing the model source keeps the endpoint
Choosing GitHub Copilot alone in `yaar setup` SHALL keep the endpoint URL in the model settings, switched off, and
choosing the endpoint or both again SHALL use it without asking for the URL.

#### Scenario: Copilot only, then both again
- **WHEN** an endpoint is set up and the owner chooses source 2, later source 3
- **THEN** after 2 only Copilot models are offered and the URL is still in `models.json`; after 3 the endpoint's
  models are offered again with the same URL

### Requirement: Setup without a model source
`yaar setup` SHALL offer "none for now" as fourth model source, ask for no endpoint, key or sign-in then, and go on with the next
step. Endpoint URL, key variable, prices and a stored key SHALL be kept.

#### Scenario: None for now
- **WHEN** the user answers 4 at "Model source"
- **THEN** both sources are switched off, the model check is left out and the setup goes on with the project

#### Scenario: Back to the endpoint
- **WHEN** the user later chooses 1
- **THEN** the earlier endpoint URL and the stored key are used again
