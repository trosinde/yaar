---
name: yaar-new-rule
description: Write a new YAAR rule in the rule repository from the project's rule template and category instructions. Use when the user wants a new rule ("write a rule that forbids X", "make a rule from this review comment", "new rule for our logging guideline"). Not for changing an existing rule (yaar-improve, yaar-gym-improve).
---

# YAAR new rule

A new rule follows the rule repository's own template and category instructions (change add-rule-templates, decision
60). Runs the `yaar` command line; writes one rule file; never commits or pushes.

## Steps

1. **Project.** If the user names no project, run `yaar projects` and ask which one. The rule folder is the project's
   rule folder (`yaar projects show <name>`).
2. **Is a rule the right tool?** Decide before you write, and say the result without being asked:
   - **Something else decides it exactly** – then say so first, name the tool and why:

     | The request | Better tool |
     |---|---|
     | counting, naming patterns, a missing attribute, unused code, a forbidden call | an analyzer (Roslyn, SonarQube, `.editorconfig`) |
     | which project, namespace or class may depend on which; cycles | an architecture test |
     | known vulnerable packages, secrets anywhere in the repository | a scanner |
     | formatting | the formatter |

     A tool like this finds every case, costs nothing per pull request and never guesses. Offer to describe the check for it,
     and offer the part that needs judgement as the rule: "a class implements more than five interfaces" is an
     analyzer's job, "the interfaces of this class do not belong together" is a rule. If the user wants the rule all the
     same, write it and name its limit in one sentence.
   - **Overlap.** Look through `yaar rules list --project <name> --plain` for a rule that finds the same problem. If
     there is one, propose to improve it (`yaar-gym-improve`) or to add a case, and stop for the user's choice.
3. **What does the model have to see?** It gets the changed files that match `applies_to` as a diff with three lines
   around each change. It can read further files with `read_file` when it knows the exact path – at most 400 lines per call and
   8 rounds of calls. When the rule names `list_folder`, it can also see the names in one folder (not recursive, at most 200 entries). It
   cannot search file contents or find callers. Say which case applies:
   - **in the diff** – nothing more to do;
   - **in a file with a known path** – choose the cheapest way that works, in this order: (1) widen `applies_to` when both
     sides are changed together; (2) put a short, stable fact into `## Context`; (3) name the file to read in
     `## Instructions`; (4) have the team keep an overview file in the code repository (for example `docs/building-blocks.md`,
     or a draw.io diagram as PNG with its copy included) and let the rule read that;
   - **only by searching the whole code** – no rule can do that; go back to step 2 and propose the better tool.
   For documentation next to the code: with a fixed file name, "For each changed file read `docs/README.md` in
   the same folder; if it is missing, try one folder up, at most three times." When the name differs per folder, "Call `list_folder` on
   `docs` in the same folder and read the files whose names start with `design`; if there is no such folder, try one folder up, at most
   three times." – never a list of file names in `## Context`, it goes out of date. Say the risk: every listing and every miss is
   another round, and after 8 rounds the rule ends with an error.
4. **Read the templates.** Read `templates/rule.md` (or the one template file in `templates/`) and
   `templates/categories.md`. If either is missing or `yaar rules template --project <name>` says the template would be
   updated, tell the user once that the manager's "Update template" (or `yaar rules template --project <name>
   --publish`) brings them up to date, then go on with the current format from the template that `yaar rules template`
   describes.
5. **Category.** Choose the category whose "Belongs here" fits and whose "Does not belong here" does not; say which one
   and why in one sentence. When none fits, propose a new category with its id prefix and stop for the user's yes.
   Never guess a category that has no section.
6. **Id.** From the list of step 2 take the category's id prefix and the next free number.
   Never reuse an id, also not one of a deprecated rule.
7. **Write.** Copy the template into `rules/<category>/<short-name>.md`, fill every field and section in English (also
   when the source or the instructions are German), keep `status: draft`, take the typical level of the category unless
   the rule clearly needs another. Leave out the template's comments and the own block. Never write `## Examples`.
   - `applies_to`: as narrow as possible; both sides when two files must fit together. Never leave `**/*` out of habit.
   - `Instructions`: start from the change. When that is not enough, say explicitly what to read ("Read the whole file
     with read_file, not only the changed lines") and what to compare with what.
   - `Fail when`: each point leads to one line and can be decided from what the model sees.
   - `Do not flag`: the look-alikes that are fine, and "do not guess about code you did not read".
   - `Context`: only what the model needs and cannot see: paths, a table, terms. Links are not opened; ask for the
     content. Paths must exist in the code repository; ask, never invent one. Leave the section out when it is empty.
8. **Check.** `yaar rules validate --project <name>`; fix every error in the new file. Then the final check with
   `yaar-rule-check`: solve its open points with the user before you go on.
9. **Next.** Offer `yaar-examples` or `yaar gym add-case` for a synthetic bad and good case, then the gym (`yaar-gym`).
   A rule that reads a file outside `applies_to` also needs at least one case from a pull request: in a synthetic case that file does not
   exist, so the gym would not show whether reading works.

## Rules

- One rule per file; one concern per rule. Split a request that mixes concerns and say so.
- No sentence such as "one finding per cause" or "list further places": YAAR groups findings with one cause after the review, also
  between rules.
- `sources` names the guideline, document or review comment the rule comes from; never invent one – ask.
- Status, model, level and severity change later only through a release; a new rule is always a draft.
