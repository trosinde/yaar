# Proposal: add-gym-release

## Why

`add-gym-measure` tells whether a model finds what a rule should find (gate 1). Before a rule reviews real pull
requests, it must also stay quiet where it should (gate 2), be classified consistently, and be released in the rule
repository so every user gets the same status (concept section 5, decisions 11, 16, 23).

## What Changes

- Gate 2: the model to release has no finding on any good case in any run of the latest measurement.
- `yaar gym classify <root> <rule-id>`: proposes level and severity against the definitions and examples in
  `yaar.json` and the most similar released rules, with a one-sentence reason (decision 23).
- `yaar gym release <root> <rule-id> [--status observe|released] [--model <id>] [--level <id>] [--severity <s>]`:
  checks gate 1 and gate 2 on the latest result, writes `status`, `model`, `level`, `severity` into the rule file,
  and commits rule and result file in the rule repository. Refused when a gate fails, with the reason.
- `yaar gym add-case <root> <rule-id> --name <n> --expect finding|clean --file <path> --from <local file> [--line <n>]`:
  adds a dry-run case to `evaluation/expected-findings.md`, e.g. a false positive as a new good case.
- Gym skill for OpenCode and Copilot CLI (`skills/yaar-gym/SKILL.md`): measure, show, improve the rule text with the
  person, classify, confirm, release.
- Not in this change: rule discovery (change 7).

## Impact

- New capability `gym-release`; uses `gym-measure`, `rule-format`, `model-access`.
- `yaar.json`: optional `definition` and `examples` per level, new optional `severities` with the same fields.
- The release commit is made with the local git identity of the person; nothing is pushed.
