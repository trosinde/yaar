# Proposal: add-rule-templates

## Why

New rules should follow the rule repository's own template and land in the right category with the right id prefix.
Today the template in `templates/` is written by hand and goes stale when the rule format changes, and nothing tells
the skills what belongs into which category. Owner request of 19.12.2026 (test of v0.0.1-rc2); concept document
"YADE – Regel-Vorlage und Kategorie-Anweisungen im Regel-Repo".

## What Changes

- `templates/rule.md` is generated from the current rule format (front matter with hints, the levels of `yade.json`,
  every section). Text between `<!-- own -->` and `<!-- /own -->` stays on every update. A hand-written template keeps
  its file name and is kept as `<name>.previous.md` before it is replaced.
- `templates/categories.md` holds one section per category (folder below `rules/`) with ID prefix, Belongs here, Does
  not belong here, Typical level and Examples. An update adds an empty section with the id prefix for every category
  that has none; it never changes existing sections.
- Command line: `yade rules template <root> [--write | --publish]` – without a flag it only shows what would change;
  `--publish` commits the folder `templates` and pushes the rule branch.
- Manager, page Rules: button "Update template" (one question naming what changes, then commit and push, job links back
  to the page) and a line naming the categories without instructions.
- New skill `yade-new-rule`: reads both files, chooses the category and the next free id, writes the rule in English
  as a draft, validates it, and proposes a new category instead of guessing.
- Skill `yade-wiki` names the commit of decision 59.

## Impact

- Capability `rule-templates` (new). Core `RuleTemplates`, Application `RuleTemplateService`, CLI `RulesCommand.Template`,
  manager rules page, skills. Decision 60. Manual chapter 06, `docs/rules.md`.
