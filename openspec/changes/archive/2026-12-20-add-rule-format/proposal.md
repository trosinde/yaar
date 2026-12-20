# Proposal: add-rule-format

## Why

Every part of YADE (review, gym, quality report) reads the same rules. The rules that exist today live in a
rule repository (59 rules in five categories, in use by an existing review agent). YADE must read them
unchanged, so the format is taken from those rules and not invented: one Markdown file per rule, YAML front
matter plus a fixed body structure. YADE adds optional fields (`model`, `status`, `sets`) for the gym.

## What Changes

- Rule format: one `.md` file per rule under `<root>/rules/<category>/`, YAML front matter plus Markdown body.
  - Required front matter: `id` (`<CATEGORY>-<NNN>`, unique), `title`, `enabled`, `level`, `severity`
    (`critical`, `major`, `minor`), `tags`, `sources`. Optional: `applies_to`.
  - YADE extensions, optional: `model`, `status` (`draft`, `observe`, `released`, `deprecated`), `sets`.
  - Required body: `# <title>`, `## Objective`, `## Instructions`, `## Pass when`, `## Fail when`, `## Finding`.
    Optional: `## Do not flag`, `## Context`.
  - Unknown fields and sections are kept and ignored.
- JSON Schema of the front matter in `schemas/rule.schema.json`.
- `Yade.Core`: rule model and loader (`RuleLoader`) with defaults and per-field errors with file and line.
- Configurable level list (default `L1`–`L4`) and `defaultModel` in `yade.json`.
- New console project `Yade.Cli` with `yade rules validate <root>`.
- Synthetic demo rules under `demo/rules/` cover every field and every status.
- Not in this change: the model catalog and the check that `model` exists in it (change 3).

## Impact

- New capability `rule-format`.
- New project `src/Yade.Cli`, new package `YamlDotNet` in `Yade.Core` (approved by the owner, design D1).
- Replaces the earlier plan to use the Agent Skills format (`SKILL.md` folders): the existing rules are the
  reference. `docs/konzept/yade-konzept.md` section 2 is updated.
