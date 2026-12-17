# Proposal: add-rule-format

## Why

Every part of YADE (review, gym, quality report) reads the same rules. Before any of them is built, the rule
format must be fixed, checked by code and documented, so that rule authors get clear errors and rules stay
usable in other tools that read the Agent Skills format (they read only `name` and `description`).

## What Changes

- Rule format: one folder per rule with `SKILL.md`, YAML front matter plus Markdown body. Required `name`,
  `description`; optional `model`, `level`, `severity`, `status`, `sets`, `applies_to`; unknown fields are kept
  and ignored.
- JSON Schema of the front matter in `schemas/rule.schema.json`, so editors can validate rules too.
- `Yade.Core`: rule model and loader (`RuleLoader`) with defaults (`status: draft`, default model and level
  from configuration) and per-field errors with file and line.
- Configurable level list (default `L1`–`L4`) in `yade.json`.
- New console project `Yade.Cli` with `yade rules validate <path>`: lists every rule with status, exit code 1 on
  any error.
- Synthetic demo rules under `demo/rules/` cover every field and every status.
- Not in this change: model catalog (change 3), the check that `model` exists in the catalog (added with
  change 3), extracting the format from real rules (done by the owner locally, outside this repository).

## Impact

- New capability `rule-format`.
- New projects `src/Yade.Cli`, new package `YamlDotNet` in `Yade.Core` (needs the owner's OK, see design D1).
