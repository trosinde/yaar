## ADDED Requirements

### Requirement: Default model in setup and dialogue
`yade setup` and the project dialogue SHALL show the current default model and SHALL let the user keep it with Enter or
change it by number.

#### Scenario: Set default is shown
- **WHEN** a project's `yade.json` has `defaultModel: model-a` and `yade setup` runs with answer `2`
- **THEN** setup shows `model-a` as current and marked, and `yade.json` then has `defaultModel: model-b`

#### Scenario: Missing default
- **WHEN** rules have no model and `yade.json` has no `defaultModel`
- **THEN** setup says that none of the rules can be loaded and asks for the default model
