## ADDED Requirements

### Requirement: Show a measurement again
`yaar gym show` SHALL print the last measurement of a rule as one table with one row per model and the columns model,
one per case, total, gate 1, cost in USD and mean time, without calling a model.

#### Scenario: Two models, one without price
- **WHEN** DEMO-001 was measured with model-a (priced) and gpt-4.1-mini (no price) and `gym show` runs
- **THEN** the row of model-a shows `■■`, `100 %`, `passed` and a cost, the row of gpt-4.1-mini shows `unknown`, and
  the last line is `Proposal: model-a`

#### Scenario: No measurement
- **WHEN** the rule was never measured
- **THEN** it says so and exits with 1

### Requirement: Earlier measurements
`yaar gym show --list` SHALL list every measurement of the rule, newest first.

#### Scenario: Two measurements
- **WHEN** DEMO-001 was measured twice
- **THEN** the list has two lines, the first with date, `proposal model-a` and `model-a 100 %`
