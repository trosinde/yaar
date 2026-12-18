---
name: yade-rules
description: Show the rules of a YADE project as a fixed table. Use when the user asks which rules a project has, which rules are active, released or still in development, or wants to pick a rule ("show the rules of demo", "which rules are active?").
---

# YADE rules

Runs the `yade` command line and shows its output. Never write your own summary of the rules.

## Steps

1. **Project.** If the user names no project, run `yade projects` and ask which one.
2. **Table.** Run `yade rules list --project <name>`. Add `--active` only when the user asks for active rules
   (the ones that run in a review).
3. **Show it unchanged.** Print the output exactly as the command printed it, as Markdown and not inside a code block,
   so it renders as a table: one table with a Category column, numbered rows.
   Do not summarize, regroup, shorten or add columns. Below it, one line at most, for example "3 of 7 rules in review".
4. **Pick.** Ask whether the user wants to do something with one rule; they answer with the number or the id from the
   table. Then continue with `yade-gym` (measure, improve, release) or `yade-review` (apply it to a pull request).

## Columns

- **Category**: the folder of the rule below `rules/`.
- **Status**: draft, observe, released, deprecated (the rule's own `status`).
- **In review**: yes when the rule is enabled and observe or released; only those run in `yade review run` by default.
- **Level**: how demanding the rule is, from `yade.json` (default L1 mechanical, L2 convention, L3 design, L4 systemic).
- **Measured**: date of the last measurement; `✓ <model>` when a model passed, `✗ bad x/y, good a/b` when none did, `-`
  when never measured.
- **Next**: the next step for the rule (add cases, measure, release when it held up, active, disabled, retired).

If the command reports that the rule folder is on another branch, tell the user to switch it; never switch it yourself.
