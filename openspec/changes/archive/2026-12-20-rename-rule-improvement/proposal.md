# Proposal: rename-rule-improvement

## Why
"Rule development" named two things: sharpening an existing rule on a pull request (skill `yade-develop`) and, for the
owner, defining a new rule. That was confusing.

## What Changes
- Sharpening an existing rule is **rule improvement**: skill `yade-improve`, change folder `add-rule-improvement`,
  run hint "Rule improvement: nothing is posted."
- **Rule development** means defining new rules (roadmap 7, renamed from `add-gym-discover` to `add-rule-development`).
- `yade setup` removes the old skill folder `yade-develop`, so agents do not see both.
- Decision 31.

## Impact
Skill folder, `SetupCommand.cs`, `ReviewCommand.cs`, docs, roadmap, tests.
