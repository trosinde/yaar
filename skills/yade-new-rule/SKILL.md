---
name: yade-new-rule
description: Write a new YADE rule in the rule repository from the project's rule template and category instructions. Use when the user wants a new rule ("write a rule that forbids X", "make a rule from this review comment", "new rule for our logging guideline"). Not for changing an existing rule (yade-improve, yade-gym-improve).
---

# YADE new rule

A new rule follows the rule repository's own template and category instructions (change add-rule-templates, decision
60). Runs the `yade` command line; writes one rule file; never commits or pushes.

## Steps

1. **Project.** If the user names no project, run `yade projects` and ask which one. The rule folder is the project's
   rule folder (`yade projects show <name>`).
2. **Read the templates.** Read `templates/rule.md` (or the one template file in `templates/`) and
   `templates/categories.md`. If either is missing or `yade rules template --project <name>` says the template would be
   updated, tell the user once that the manager's "Update template" (or `yade rules template --project <name>
   --publish`) brings them up to date, then go on with the current format from the template that `yade rules template`
   describes.
3. **Category.** Choose the category whose "Belongs here" fits and whose "Does not belong here" does not; say which one
   and why in one sentence. When none fits, propose a new category with its id prefix and stop for the user's yes.
   Never guess a category that has no section.
4. **Id.** Run `yade rules list --project <name> --plain`, take the category's id prefix and the next free number.
   Never reuse an id, also not one of a deprecated rule.
5. **Write.** Copy the template into `rules/<category>/<short-name>.md`, fill every field and section in English (also
   when the source or the instructions are German), keep `status: draft`, take the typical level of the category unless
   the rule clearly needs another. Leave out the template's comments and the own block. Never write `## Examples`.
6. **Check.** `yade rules validate --project <name>`; fix every error in the new file.
7. **Next.** Offer `yade-examples` or `yade gym add-case` for a synthetic bad and good case, then the gym (`yade-gym`).

## Rules

- One rule per file; one concern per rule. Split a request that mixes concerns and say so.
- `sources` names the guideline, document or review comment the rule comes from; never invent one – ask.
- Status, model, level and severity change later only through a release; a new rule is always a draft.
