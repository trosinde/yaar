# Tasks: add-gym-release

## 1. Gates and result

- [x] 1.1 Read the latest result file and detect a stale one (D1). Verify: `GymResultsTests` (newest wins, none, stale).
- [x] 1.2 Gate 2 and gate messages (D2). Verify: `GymResultsTests` (3 of 5 refused, false positive refused, unknown model).

## 2. Classification

- [x] 2.1 Definitions and examples for levels and severities in `yade.json`, built-in defaults (D3). Verify:
  `ClassificationTests` (read, defaults, bad severity id).
- [x] 2.2 Similar released rules and the classify call (D3). Verify: `ClassificationTests` on the fake endpoint (proposal,
  similar rules order, unknown level refused).

## 3. Release and cases

- [x] 3.1 Front matter update keeping every other byte, reload check (D4). Verify: `RuleFileWriterTests`.
- [x] 3.2 Release commit (D5). Verify: `GymReleaseTests` on a local git repository (commit content and message, staged
  changes refused, `--no-commit`).
- [x] 3.3 `add-case` (D6). Verify: `AddCaseTests` (new section, existing section, duplicate name).

## 4. Commands, skill, docs

- [x] 4.1 `yade gym classify|release|add-case`. Verify: `GymCommandTests` (exit codes, output quoted in design D3).
- [x] 4.2 `skills/yade-gym/SKILL.md` and `docs/gym.md` (English). Verify: review in the pull request.

## 5. Owner

- [ ] 5.1 The owner measures, classifies and releases one demo rule with real models locally. Verify: owner confirms
  the commit in a local copy of `demo` (nothing pushed, no endpoint data committed).
