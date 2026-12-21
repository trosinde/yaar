# Proposal: add-reference-rules

## Why
YAAR measures the rules of its users, but nothing measures YAAR itself. A change of the prompt, of the diff or of the read tool can make
every rule better or worse, and today nobody notices until real reviews go wrong. The demo rules prove that files load, not that a rule
sees what it needs.

Owner request, 2026-12-21: a fixed set of best practice rules (interface design and others) with good and bad cases that always runs in the
development of YAAR, so that the quality of the rule system stays known.

A second gap shows up on the way: a dry-run case gives every file as new. A rule that has to read the unchanged part of a file, or a file
outside the change, cannot be tested with synthetic data, because everything already stands in the diff.

## What Changes
- **Reference set** `demo/reference/`: rules with bad and good cases, synthetic only, chosen by what the model has to see: the diff alone,
  the rest of a changed file, or a file the rule names.
- **Dry-run cases with a state before the change** (`- before: <path>`): the diff holds only what really changes, unchanged files can be read
  with `read_file` but do not stand in the diff. Useful for the rules of every user, not only for the reference set.
- **Every pull request, without a model:** tests check that the set loads and that each case shows the model exactly what it should: what
  stands in the diff, what must not, and what `read_file` returns. No key, no cost, the same result every time.
- **With real models, started by a person:** `build/Measure-Reference.ps1` measures the set and compares it with the stored baseline: hits,
  false positives, tokens, cost. The result is committed.
- **Reminder:** when prompt version, rules or cases are newer than the baseline, CI says so as a warning on the pull request, and the
  release stops until the set has been measured again.

## Impact
- Capabilities: new `reference-rules`, changed `gym-measure`.
- Code: `ExpectedFindings`, `TestCase`, `CaseInput`; new tests in `Yaar.Core.Tests`; script in `build/`; `ci.yml`, `release.yml`.
- The prompt stays as it is. Existing dry-run cases without `before` give the same diff as today.
- Not part: a run with real models in GitHub Actions (needs a key in a public repository), rules for reviewing the code of YAAR (they belong
  into their own rule repository), pull requests of other projects.
