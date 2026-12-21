# Tasks: add-reference-rules

## 1. Cases with a state before the change
- [ ] 1.1 Read `- before: <path>` with its code block in `ExpectedFindings` and `TestCase`; errors name file, line and case (D2).
  Verify: `ExpectedFindingsTests` with changed, unchanged and new files and a `before` without a block.
- [ ] 1.2 `CaseInput.DryRun` makes the diff through git and `ChangeDiff`; `read_file` returns every file of the case. Verify: `CaseInputTests`;
  cases without `before` give the same diff as before this change.
- [ ] 1.3 `yaar gym add-case` takes `--before <local file>`. Verify: `GymCommandTests`.

## 2. Reference set
- [ ] 2.1 Move `reference/` of this change to `demo/reference/`, with `yaar.json` and `visibility.json` (D3, D4). Verify: `yaar rules validate
  demo/reference` ends with 0 errors; the tests that copy `demo/` still pass.
- [ ] 2.2 `ReferenceRulesTests`: every rule loads, has a bad and a good case, and every case has an entry in `visibility.json`. Verify: the test
  itself; removing one entry turns it red.
- [ ] 2.3 `ReferenceVisibilityTests`: diff and `read_file` of each case against `visibility.json`. Verify: with `--unified=10` the case
  "foreign member" turns red.

## 3. Measuring with real models
- [ ] 3.1 `build/Measure-Reference.ps1`: measures all rules of the set, compares with `baseline.json`, `-Update` writes it (D5). Verify: Pester test
  or a run against the fake model of the tests: better, same and worse.
- [ ] 3.2 CI warning and release stop when the baseline is out of date (D5). Verify: `ReferenceBaselineTests` for no, current and old baseline.
- [ ] 3.3 Owner runs the first measurement and commits the baseline. Verify: every rule passes gate 1 and gate 2 with at least one model;
  a rule that does not is improved or leaves the set.

## 4. Documentation
- [ ] 4.1 `docs/gym.md` and manual chapter 7: cases with `before`. `docs/development.md`: when to measure the set. `docs/decisions.md`: one entry.
  Verify: `build/check-docs.py`.
