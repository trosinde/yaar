# Design: add-rule-format

## D1 YAML parser

Front matter is YAML. `YamlDotNet` (MIT) is the common choice in .NET. Approved by the owner on 2026-12-17
(pull request #1).

## D2 Compatible with the existing rules

The format is derived from an existing rule repository (its README "Rule format", `templates/rule.md` and its
59 rules). Findings from reading it:

- One flat file per rule, `rules/<category>/<kebab-name>.md`; the category is the folder name.
- `level` is used by every rule (`L1` 7, `L2` 24, `L3` 22, `L4` 6) but is missing in that README table and
  template. Here it is a documented, required field.
- `severity` is `critical`, `major`, `minor` (2 / 17 / 40 rules), not `action_required` / `informational`.
- `enabled` is required and the only lifecycle switch there. YADE needs more (gym), see D4.
- `sources` and `tags` are required; a finding refers to `sources`.
- A rule never mentions specific pull requests, people or dates (rule writing guideline).

## D3 Loading

- The loader reads every `*.md` file under `<root>/rules/` recursively. Other folders (`templates/`,
  `evaluation/`) are never read as rules.
- A file must start with a line `---`; the front matter ends at the next line `---`. Anything else is the
  body. A file without front matter is an error ("missing front matter").
- `id` must be unique across the root. A category prefix of `id` that differs from the folder name is not an
  error (the format does not require them to match).
- The body must contain the required sections as `##` headings in any order; `# <title>` must equal `title`.

## D4 Defaults and the lifecycle

| Field | Missing → |
|---|---|
| `status` | `enabled: false` → `deprecated`, otherwise `released` |
| `model` | `defaultModel` from `yade.json`; none configured → error |
| `sets` | empty |
| `applies_to` | all files |

`status` missing means `released` (the concept said `draft`), because the existing rules are in production use
and must keep running unchanged. Rules created by the gym write `status: draft` explicitly. `enabled: false`
together with a `status` other than `deprecated` is an error (contradiction).

## D5 Errors

Every error names file, line (when known), field and expected values, e.g.
`rules/x/y.md:4 severity: unknown value 'high' (expected critical, major, minor)`. The loader collects all
errors of all rules instead of stopping at the first.

## D6 Configuration `yade.json`

Searched in the rule repository root. Keys: `levels` (list of ids with label), `defaultModel`. Missing file →
built-in defaults (`L1` Mechanical, `L2` Convention, `L3` Design, `L4` Systemic; no default model).
