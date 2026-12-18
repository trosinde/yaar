# Tasks: add-rule-examples

## 1. Core
- [x] 1.1 `RuleExamples`: pick, render, write, strip; fingerprint without the section. Verify: `RuleDocsTests`.

## 2. Application and command line
- [x] 2.1 `RuleDocsService.WriteExamples`, `yade rules examples`. Verify: `ServiceTests`.
- [x] 2.2 `GymService.Release` writes the examples, refuses `released` without them, restores on failure. Verify: `GymCommandTests` (release as observe), review.

## 3. Skills and docs
- [x] 3.1 Skill `yade-examples`, `yade-gym` step 5, decision 44, rules.md, manual. Verify: `ManualTests`, review.
