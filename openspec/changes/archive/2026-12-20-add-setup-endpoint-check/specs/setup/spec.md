## ADDED Requirements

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
