## ADDED Requirements

### Requirement: Setup without a model source
`yade setup` SHALL offer "none for now" as fourth model source, ask for no endpoint, key or sign-in then, and go on with the next
step. Endpoint URL, key variable, prices and a stored key SHALL be kept.

#### Scenario: None for now
- **WHEN** the user answers 4 at "Model source"
- **THEN** both sources are switched off, the model check is left out and the setup goes on with the project

#### Scenario: Back to the endpoint
- **WHEN** the user later chooses 1
- **THEN** the earlier endpoint URL and the stored key are used again
