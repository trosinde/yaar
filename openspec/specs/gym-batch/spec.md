# gym-batch Specification

## Purpose

Lets the owner measure and release a whole set of untested rules with one confirmation instead of one prompt per rule.

## Requirements

### Requirement: Batch of rules with one confirmation
The skill `yaar-gym-batch` SHALL take the rules whose Next is `measure` in `yaar rules list`, or the rules the user
names, ask once for the whole batch with the most model calls it can take, and then work through them without asking
per rule.

#### Scenario: Start
- **WHEN** the user asks to work through the untested rules of a project
- **THEN** the skill shows the rule table, names the rules of the batch and asks once

### Requirement: Passing rules become observe, the others stay
For each rule the skill SHALL measure it and, when a model passed, release it with
`yaar gym release --status observe --model <model>`; a rule without a passing model or with a refused release SHALL
stay unchanged, and the skill SHALL go on with the next rule.

#### Scenario: Model passed
- **WHEN** the measurement ends with `Proposal: model-a`
- **THEN** the rule is released as `observe` with `model-a` in a local commit and the next rule is measured

#### Scenario: No model passed
- **WHEN** the measurement ends with `Proposal: none (no model passed gate 1)`
- **THEN** the rule stays a draft and appears as "no model passed" in the summary

#### Scenario: Details after every rule
- **WHEN** a rule of the batch was measured, whether a model passed or not
- **THEN** the skill shows the gym table of `yaar gym show` for that rule unchanged (boxes per case and model, total,
  gate 1, cost, mean time, proposal), without being asked

#### Scenario: Reason and help when a rule does not pass
- **WHEN** no model passed, the measurement is incomplete or the release is refused
- **THEN** below the table the skill quotes the line that says why and names what would help (for example sharpen
  `Do not flag` for the good case with a finding, or check budget and network for runs that could not reach the model)

#### Scenario: Model source down
- **WHEN** two rules in a row end as incomplete
- **THEN** the batch stops and the summary so far is shown
