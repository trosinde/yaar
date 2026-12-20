# Proposal: add-gym-batch-skill

## Why
The owner works through untested rules the same way every time: measure, and when a model passed, set the rule to
`observe` with that model, then the next rule. Today each step needs the same instruction in the prompt again.

## What Changes
- New skill `yaar-gym-batch` (shipped with yaar, installed by `yaar setup`): takes the rules whose Next is `measure`
  (or the ones the user names), asks once for the whole batch, then per rule runs `yaar gym measure` and, when a model
  passed, `yaar gym release --status observe --model <model>`, and goes on without asking. Rules without a passing
  model stay unchanged. After every rule the gym table of `yaar gym show` (passed or not), and for a rule that did
  not pass the reason and what would help. At the end one table with the result per rule.
- No change to the command line; decision 39.

## Capabilities

### New Capabilities
- `gym-batch`: working through several rules in the gym with one confirmation.

### Modified Capabilities
None.

## Impact
`skills/yaar-gym-batch/SKILL.md`, setup test, manual chapters 7 and 11, decision 39.
