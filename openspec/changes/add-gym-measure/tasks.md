# Tasks: add-gym-measure

## 1. Test cases

- [x] 1.1 `ExpectedFindings` parser for `evaluation/expected-findings.md` (design D1). Verify: `ExpectedFindingsTests`
  (dry-run cases, pull request case, broken case with file and line, unknown fields ignored).
- [x] 1.2 Minimum cases from `yade.json` `gym` (D1). Verify: `ExpectedFindingsTests` (missing good case message,
  raised minimum, dry run only accepted), `GymSettingsTests`.
- [x] 1.3 `demo/evaluation/expected-findings.md` with synthetic bad and good cases for `DEMO-001`. Verify:
  `ExpectedFindingsTests.Demo_cases_are_valid`.

## 2. Measuring

- [x] 2.1 Change and read tool per case: dry run as new files, pull request as diff from the cache (D2). Verify:
  `CaseInputTests` (diff text, `applies_to` filter, path outside the working copy refused).
- [x] 2.2 Findings format and hit check (D3, D4). Verify: `HitTests` (file match, ±3 lines, good case, no file).
- [x] 2.3 `GymMeasure` with runs, models, parallel limit, gate 1, proposal (D4). Verify: `GymMeasureTests` on the fake
  endpoint (two models, cheapest passing, false positive, failed call, no price).
- [x] 2.4 Model selection: `--models`, `gym.models` plus the rule's model, rule's model (D4). Verify: `GymMeasureTests`
  (defined set, command line wins, unknown model before any call).

## 3. Command and view

- [x] 3.1 Result view and result file (D5). Verify: `GymReportTests` (line format quoted in the design, `dry run only`,
  JSON file content).
- [x] 3.2 `yade gym measure <root> <rule-id> [--models a,b] [--runs n] [--parallel n] [--models-file f] [--cache d]`.
  Verify: `GymCommandTests` (demo exit 0, failing model exit 1, unknown rule, usage exit 2).

## 4. Documentation

- [x] 4.1 `docs/gym.md` (English): file format, gate 1, view, result file. Verify: review in the pull request.

## 5. Owner

- [ ] 5.1 The owner runs `yade gym measure demo DEMO-001 --models <two real models>` against the real endpoint.
  Verify: owner confirms the view and the cost estimate (no endpoint data is committed).
- [ ] 5.2 The owner checks whether the real rule repository's `evaluation/expected-findings.md` fits design D1 and
  says what to align. Verify: owner decision in the pull request (no rule content is committed).
