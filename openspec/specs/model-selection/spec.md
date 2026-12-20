# model-selection Specification

## Purpose

Keeps the owner's earlier choice of gym and default models visible and kept when the model list is shown again.

## Requirements

### Requirement: Saved models stay marked across model sources
The model lists SHALL mark a saved gym or default model when the list offers the same id or the same model of another
provider, and SHALL name saved gym models that are not offered at all; Enter SHALL keep the saved choice.

#### Scenario: Chosen with Copilot, listed by the endpoint
- **WHEN** `yaar.json` has `copilot/gpt-6.2-sol` in `gym.models` and the list shows `azure_ai/gpt-6.2-sol`
- **THEN** that row is marked with `*`

#### Scenario: Model no longer offered
- **WHEN** a saved gym model is not offered by the model source under any id
- **THEN** the dialogue prints `Selected now, but not offered by the model source: <id> (Enter keeps them)`
