## ADDED Requirements

### Requirement: GitHub Copilot models
When switched on, YADE SHALL offer the models of the user's GitHub Copilot license as `copilot/<id>` and SHALL send
calls of these models to GitHub Copilot, all others to the endpoint.

#### Scenario: Routing
- **WHEN** a gateway with a Copilot backend runs `copilot/model-c` and then `model-a`
- **THEN** the backend gets the first call and the endpoint the second

#### Scenario: Catalog
- **WHEN** the endpoint lists `model-a` and Copilot `copilot/model-c`
- **THEN** the catalog has both and `model-a` keeps its price

### Requirement: Switch
`yade models copilot on|off` SHALL set only the `copilot` key of the model settings file.

#### Scenario: On and off
- **WHEN** `yade models copilot on` and then `off` run on a settings file with prices
- **THEN** the setting is true, then false, and the prices are unchanged

### Requirement: Restricted sessions
A Copilot call SHALL offer only YADE's read tools and SHALL refuse every other permission.

#### Scenario: Shell request
- **WHEN** the Copilot runtime asks for a shell, write or URL permission during a call
- **THEN** it is rejected

### Requirement: Model names across providers
YADE SHALL resolve a model id of one provider to the same model of another provider by its name, and SHALL prefer
GitHub Copilot when both offer it.

#### Scenario: Trained with Copilot, run on the endpoint
- **WHEN** a rule has `model: copilot/claude-sonnet-5.5` and only the endpoint with `azure_ai/claude-sonnet-5-5` is set up
- **THEN** the rule runs with `azure_ai/claude-sonnet-5-5`

#### Scenario: Both providers
- **WHEN** both offer the model and the rule names the endpoint id
- **THEN** the call goes to `copilot/claude-sonnet-5.5`

### Requirement: Model source in setup
`yade setup` SHALL ask whether the models come from the endpoint, from GitHub Copilot or from both.

#### Scenario: Copilot only
- **WHEN** the user answers 2
- **THEN** the settings have Copilot on and no endpoint, the prices stay, and no API key is asked
