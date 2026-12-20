## ADDED Requirements

### Requirement: Model access is optional
YAAR SHALL work without model access. Model access SHALL exist when the endpoint is switched on and has an API key, or when GitHub
Copilot is switched on and a sign-in is known. All clients SHALL use the same answer from the application layer, computed without a
network call. Nothing that needs a model SHALL start without it.

#### Scenario: Neither key nor Copilot
- **WHEN** no API key is stored or set in the environment and GitHub Copilot is switched off
- **THEN** YAAR says there is no model access and starts no review, measurement or classification

#### Scenario: One source is enough
- **WHEN** both sources are switched on, the API key is missing and GitHub Copilot is signed in
- **THEN** model access exists

#### Scenario: Endpoint does not answer
- **WHEN** endpoint and API key are set and the endpoint cannot be reached
- **THEN** model access exists and the call reports the error

#### Scenario: Model command without access
- **WHEN** `yaar gym measure`, `yaar review run` or `yaar review pipeline` runs without model access
- **THEN** it fails before any model call and before the code is fetched, and says how to set up access
