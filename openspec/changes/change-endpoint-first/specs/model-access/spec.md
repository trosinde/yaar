## ADDED Requirements

### Requirement: Endpoint first, Copilot as the fallback
With both model sources on, YADE SHALL run a rule's model on the endpoint when the endpoint offers a model of the same
name, and SHALL ask the same model through GitHub Copilot only when the endpoint call fails. A wrong or invalid answer
SHALL NOT be retried through Copilot.

#### Scenario: Rule released with a Copilot model
- **WHEN** both sources are on, the rule's model is `copilot/claude-sonnet-5.5` and the endpoint offers
  `azure_ai/claude-sonnet-5-5`
- **THEN** the rule runs on `azure_ai/claude-sonnet-5-5`

#### Scenario: Endpoint budget used up
- **WHEN** the endpoint answers a call with an error status (for example 422, budget exceeded)
- **THEN** the same model is asked through GitHub Copilot and its answer counts

#### Scenario: Invalid answer
- **WHEN** the endpoint answers with text that is not a JSON object
- **THEN** the call fails as before and GitHub Copilot is not asked

#### Scenario: Model only Copilot offers
- **WHEN** only GitHub Copilot offers the rule's model
- **THEN** the rule runs on GitHub Copilot
