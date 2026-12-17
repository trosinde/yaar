# Design: add-rule-format

## D1 YAML parser

Front matter is YAML. Writing a parser is not worth it; `YamlDotNet` (MIT) is the common choice in .NET.
The owner approves the package in the pull request; without approval the change stops here.

## D2 Front matter boundaries

`SKILL.md` must start with a line `---`; the front matter ends at the next line `---`. Anything else is the body.
A file without front matter is an error ("missing front matter"), not a rule without fields.

## D3 Defaults

| Field | Missing → |
|---|---|
| `status` | `draft` |
| `model` | `defaultModel` from `yade.json` |
| `level` | error (level is required by the concept) |
| `severity` | `informational` |
| `sets` | empty |
| `applies_to` | all files |

## D4 Errors

Every error names file, line (when known), field and expected values, e.g.
`demo/rules/x/SKILL.md:4 status: unknown value 'sharp' (expected draft, observe, released, deprecated)`.
The loader collects all errors of all rules instead of stopping at the first.

## D5 Configuration `yade.json`

Searched in the rule repository root. Keys: `levels` (list of ids with label), `defaultModel`. Missing file →
built-in defaults (`L1` Mechanical, `L2` Convention, `L3` Design, `L4` Systemic; no default model, so a rule
without `model` is an error until one is configured).
