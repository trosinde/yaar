# Proposal: add-gym-improve-skill

## Why
When a rule fails gate 1, the owner improves it the same way every time, and these steps led to better results:
first check whether the rule overlaps another one, then whether it is too specific or too general, and only then
whether the test case is the problem and synthetic cases are needed. Later the usage statistics decide whether the rule
is worth it at all. Today this order lives only in the owner's head; `yade-gym` step 3 just says "propose a change".

## What Changes
- New skill `yade-gym-improve` (shipped with yade, installed by `yade setup` like every folder under `skills/`):
  1. overlap with another rule → merge or retire instead of tuning,
  2. too specific or too general, with the run that shows it → rule change as a diff, only after the user agreed,
  3. else the case: synthetic cases with `yade gym add-case`, a bad one and where possible a similar good one,
  4. measure again (as in `yade-gym`), at most three rounds, then the user decides,
  5. usage statistics (`yade stats show`) when there is data: a rule that never finds anything is a candidate to retire,
  6. one line per round in `evaluation/results/<rule-id>/improvements.md` in the rule repository, so nothing is tried
     twice.
- Which model fits is not part of the skill: the gym already measures several models.
- `yade-gym` step 3 points to the new skill.
- No change to the command line; decision 44.

## Capabilities

### New Capabilities
- `gym-improve`: improving a rule that fails gate 1 in a fixed order.

### Modified Capabilities
None.

## Impact
`skills/yade-gym-improve/SKILL.md`, `skills/yade-gym/SKILL.md`, setup test, manual chapters 7 and 11, decision 44.
