## ADDED Requirements

### Requirement: Models on the gym page
The gym page SHALL show the gym models with their number and the default model, and SHALL let the user choose both there
from the models of the model sources, cheapest first. Saving SHALL write `gym.models` and `defaultModel` to `yade.json` and
commit it.

#### Scenario: Choose three models
- **WHEN** the user clicks "Choose models", ticks three models and saves
- **THEN** the page says "Gym models (3): …" and the next measurement uses them

#### Scenario: Saved model not offered
- **WHEN** `yade.json` names a model that no model source offers
- **THEN** it stays in the list, ticked, with "not offered by your model sources"
