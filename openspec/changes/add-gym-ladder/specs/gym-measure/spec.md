## ADDED Requirements

### Requirement: Cheapest model first
`yade gym measure` SHALL measure the models cheapest first and SHALL not measure more expensive models once one passed
gate 1 and gate 2, unless `--all` is given.

#### Scenario: Cheapest passes
- **WHEN** DEMO-001 is measured with model-a, model-b (cheaper) and a model without price, and model-b passes
- **THEN** only model-b is called (15 calls) and the others are shown as `not measured: cheaper model model-b passed`

### Requirement: Early stop
A model SHALL stop as soon as its result can no longer pass, and the result SHALL say why.

#### Scenario: Bad case missed
- **WHEN** model-a reports nothing on the bad case
- **THEN** its remaining cases are not run and the view shows `stopped early: '<case>' hit 0 of 5, gate 1 needs 4`
