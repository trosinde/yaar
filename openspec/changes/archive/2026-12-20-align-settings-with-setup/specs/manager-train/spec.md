## ADDED Requirements

### Requirement: Gym models section
Settings › Gym models SHALL show the card of the gym page with the gym models and the default model, and below it the minimum
number of synthetic bad and good cases of a rule. Saving SHALL write `yaar.json` and commit it. This replaces the place Settings ›
Models and prices of the requirement "Models on the gym page".

#### Scenario: Minimum cases
- **WHEN** the user sets 3 bad cases and saves
- **THEN** `gym.minBadCases` is 3 and the gym models are unchanged
