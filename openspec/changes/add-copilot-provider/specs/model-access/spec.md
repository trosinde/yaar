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
