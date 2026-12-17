# Rule format

A rule repository holds one Markdown file per rule and an optional `yade.json`:

```text
<root>/
  yade.json                 optional settings
  rules/<category>/<name>.md one rule
  templates/, evaluation/   anything else is never read as a rule
```

Check a rule repository with:

```text
yade rules validate <root>
```

It lists every valid rule as `<id>  <status>  <level>  <severity>  <model>`, then every error, then a summary.
Exit code 0 without errors, 1 with errors, 2 for an unknown command.

## File

A rule file starts with YAML front matter between two lines `---`; the Markdown body follows.

```markdown
---
id: DEMO-001
title: No silent catch
enabled: true
level: L2
severity: major
tags: [demo, error-handling]
applies_to: ["**/*.cs"]
sources: [https://docs.example.local/guidelines/error-handling]
model: gpt-4.1-mini
status: draft
sets: [demo]
---

# No silent catch

## Objective
...
```

The category is the folder below `rules/` (`code` above). The id prefix does not have to match it.
`schemas/rule.schema.json` describes the front matter for editors.

## Front matter

| Field | Required | Values | Missing means |
|---|---|---|---|
| `id` | yes | `<CATEGORY>-<NNN>`, e.g. `API-001`; unique under the root, never reused | – |
| `title` | yes | text; the body heading `# <title>` must be the same | – |
| `enabled` | yes | `true`, `false`; `false` skips the rule | – |
| `level` | yes | one of the levels in `yade.json`, default `L1` to `L4` | – |
| `severity` | yes | `critical`, `major`, `minor` | – |
| `tags` | yes | list of text, may be empty | – |
| `sources` | yes | list of at least one guideline or document the rule is based on | – |
| `applies_to` | no | list of globs of changed files | all files |
| `model` | no | model name from the model catalog | `defaultModel` of `yade.json`; error if none |
| `status` | no | `draft`, `observe`, `released`, `deprecated` | `draft` |
| `sets` | no | list of rule set names | no set |

Other fields are allowed and ignored.

Status:

- `draft`: in development; runs only when asked for.
- `observe`: passed the gym; runs locally on real pull requests, visible only to the person running it.
- `released`: runs everywhere, including the pipeline.
- `deprecated`: retired; never runs automatically.

A rule without `status` is a draft, so an existing rule needs a deliberate release before YADE runs it.
`enabled: false` together with `observe` or `released` is an error.

## Body

| Section | Required |
|---|---|
| `# <title>` (first heading) | yes |
| `## Objective` | yes |
| `## Instructions` | yes |
| `## Pass when` | yes |
| `## Fail when` | yes |
| `## Finding` | yes |
| `## Do not flag` | no |
| `## Context` | no |

Sections may come in any order. Other sections are kept and ignored. Headings inside code blocks do not count.

## yade.json

```json
{
  "levels": [
    { "id": "L1", "label": "Mechanical" },
    { "id": "L2", "label": "Convention" },
    { "id": "L3", "label": "Design" },
    { "id": "L4", "label": "Systemic" }
  ],
  "defaultModel": "gpt-4.1-mini"
}
```

Both keys are optional. Without the file, the levels above apply and there is no default model. Comments
and trailing commas are allowed. Never put an API key into this file.

## Errors

Every error names the file below the root, the line when known, the field and the expected values.
All rules are checked in one run.

```text
rules/bad/unknown-severity.md:6 severity: unknown value 'high' (expected critical, major, minor)
rules/bad/unknown-status.md:10 status: unknown value 'sharp' (expected draft, observe, released, deprecated)
rules/bad/disabled-but-released.md:10 enabled: false contradicts status: released (a disabled rule can only be draft or deprecated)
rules/bad/duplicate-id-a.md:2 id: duplicate 'BAD-003' in rules/bad/duplicate-id-a.md, rules/bad/duplicate-id-b.md
rules/bad/duplicate-id-b.md:2 id: duplicate 'BAD-003' in rules/bad/duplicate-id-a.md, rules/bad/duplicate-id-b.md
rules/bad/missing-front-matter.md missing front matter (the file must start with a line ---)
rules/bad/missing-section.md missing section 'Fail when'
0 valid rules, 7 errors
```

A rule with an error is not loaded. `demo/rules/` holds valid examples, `demo/invalid/rules/` one broken
rule per error case.
