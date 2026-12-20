# Proposal: add-gym-measure

## Why

Before a rule reviews real pull requests, the gym measures whether it finds what it should (concept section 5,
gate 1). It also lets us test the whole YAAR principle end to end on synthetic data: rule, test cases, model call,
result view.

## What Changes

- Test cases per rule in one file of the rule repository, `evaluation/expected-findings.md`: bad cases (the rule
  must report a finding) and good cases (it must not). Two kinds:
  - dry run: synthetic files written into the file itself; no pull request needed, so a new rule can be measured
    before any pull request exists;
  - pull request: reference to a real pull request (repository, ref, base and head commit, expected file and line);
    the code comes from the repository cache, never into the rule repository.
  Real pull requests are optional but an advantage; the result says whether any were used.
- Minimum: one bad and one good case per rule; the rule repository may raise it in `yaar.json`.
- Models to compare: `--models a,b`, else a defined set in `yaar.json` (`gym.models`) plus the rule's own model,
  else only the rule's model.
- `yaar gym measure <root> <rule-id> [--models a,b] [--runs 5]`: every case, every model, 5 runs each, through the
  model gateway with read tools; gate 1 = every bad case found in at least 4 of 5 runs; the cheapest model that
  passes is proposed.
- Terminal result view: five boxes per case and model, percentage, gate, cost in USD, time.
- Result file in the rule repository: `evaluation/results/<rule-id>/<timestamp>.json`.
- Shared findings format (JSON from the model), also used by the local review (change 8).
- Not in this change: gate 2 decision and release commit (change 6), rule discovery (change 7).

## Impact

- New capability `gym-measure`; uses `rule-format`, `model-access`, `repo-cache`.
- Demo: `demo/evaluation/expected-findings.md` with synthetic bad and good cases for `DEMO-001`.
- Concept: real pull requests are not a must for measuring (rule discovery from free text has none yet).
