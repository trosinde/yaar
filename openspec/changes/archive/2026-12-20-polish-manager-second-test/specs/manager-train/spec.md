## ADDED Requirements

### Requirement: Models on the gym page
The gym page and Settings › Models and prices SHALL show the gym models with their number and the default model, and SHALL let the user choose both there
from the models of the model sources, cheapest first. Saving SHALL write `gym.models` and `defaultModel` to `yaar.json` and
commit it.

#### Scenario: Choose three models
- **WHEN** the user clicks "Choose models", ticks three models and saves
- **THEN** the page says "Gym models (3): …" and the next measurement uses them

#### Scenario: In the settings
- **WHEN** the user opens Settings › Models and prices
- **THEN** the same card stands on top, without opening a project form

#### Scenario: Saved model not offered
- **WHEN** `yaar.json` names a model that no model source offers
- **THEN** it stays in the list, ticked, with "not offered by your model sources"
