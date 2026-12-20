## ADDED Requirements

### Requirement: Default model in setup and dialogue
`yaar setup` and the project dialogue SHALL show the current default model and SHALL let the user keep it with Enter or
change it by number.

#### Scenario: Set default is shown
- **WHEN** a project's `yaar.json` has `defaultModel: model-a` and `yaar setup` runs with answer `2`
- **THEN** setup shows `model-a` as current and marked, and `yaar.json` then has `defaultModel: model-b`

#### Scenario: Missing default
- **WHEN** rules have no model and `yaar.json` has no `defaultModel`
- **THEN** setup says that none of the rules can be loaded and asks for the default model
