# Proposal: add-gym-ladder

## Why
Measuring every rule with every model five times costs tokens and money. The owner wants the cheapest model first and
the expensive ones only when needed, and to stop a model once it cannot pass anyway – documented in the result.

## What Changes
- Ladder: models one after the other, cheapest first; once one passes gate 1 and gate 2, the rest are not measured.
- Early stop: a model stops when a bad case is already below the hits gate 1 needs or a good case had a finding.
- Passing models always run all runs. The proposal stays the cheapest fully measured model that passes gate 1;
  gate 2 is checked on release as before.
- View, result file and `gym show` name skipped and stopped models with the reason.
- `gym measure --all` keeps the old behaviour (all models, all runs).

## Impact
`GymMeasure.cs`, `GymReport.cs`, `GymCommand.cs`, `CommandLine.cs`, skill `yaar-gym`, `docs/gym.md`, decision 34, tests.
