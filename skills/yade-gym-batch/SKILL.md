---
name: yade-gym-batch
description: Work through several YADE rules in one go - measure each rule that is not tested yet, release it as observe with the model that passed, then go on to the next rule without asking. Use when the user wants to train, measure or release a whole set, category or list of rules ("work through the rules of demo", "measure all untested rules and set the good ones to observe").
---

# YADE gym batch

Works in a YADE project (rule repository with `rules/`, `evaluation/expected-findings.md`, `yade.json`). Runs the
`yade` command line, one rule after the other, in the foreground. Never pushes; never writes project data into this
tool's repository. For one rule with discussion (improving the text, classifying) use `yade-gym` instead.

## Steps

1. **Project.** If the user names no project, run `yade projects` and ask which one.
2. **Rules.** Run `yade rules list --project <name>` and show it unchanged (Markdown, not in a code block).
   The batch is every rule whose **Next** is `measure` (status draft, enough cases), unless the user narrows it to a
   category, a set, row numbers or ids. Rules whose Next is `add cases` cannot be measured yet: list them as skipped.
3. **One confirmation for the whole batch.** Say which rules, in which order, and the most model calls it can take:
   for each rule (gym models in `yade.json` + the rule's own model) × its cases × 5 runs; the real number is usually
   much lower, because the cheapest model runs first and the next only when it fails. Ask once: start? After the yes,
   do not ask again until the batch is done.
4. **Per rule, in order:**
   1. **Measure.** If **Last measurement** already names a proposal (a model passed before), try the release first
      (step 2) and measure only when it is refused as `measurement is older than …`. Otherwise
      `yade gym measure --project <name> <rule-id>`. Run it in the foreground, never in the background; it prints
      progress lines. At the end show the view as printed (one line per model with boxes ■ hit / □ miss, percent,
      gate 1, cost, time) and the `Proposal:` line.
   2. **A model passed** (`Proposal: <model>`, exit code 0):
      `yade gym release --project <name> <rule-id> --status observe --model <model>`. It checks gate 1 and gate 2 and
      makes a local commit (`Release <rule-id> as observe with <model> …`). Do not pass level or severity: the rule
      keeps its own; classifying is part of the later step to `released`.
   3. **No model passed** (`Proposal: none (no model passed gate 1)`): leave the rule unchanged, note "no model passed".
   4. **Incomplete** (`Proposal: none (some runs could not reach the model …)`): note "incomplete, measure again".
      If two rules in a row are incomplete, the model source is down: stop the batch and say so.
   5. **Release refused** (for example `gate 2 failed: …`): note the refusal line and leave the rule unchanged.
   6. Go straight on to the next rule.
5. **Summary.** One table: `#`, `Rule`, `Result` (observe with <model> / no model passed / incomplete / refused: … /
   skipped: add cases), `Commit`. Then:
   - rules that did not pass: improve them one by one with `yade-gym`;
   - push the rule repository yourself (`git push`), so the others get the released rules;
   - `yade rules list --project <name>` shows the new states.

## Rules

- Never change `status`, `model`, `level` or `severity` by hand; only `yade gym release` does.
- One measurement at a time. Measure several rules in parallel only when the user asks (at most 3, see `yade-gym`).
- A failing command that concerns one rule (gate, release refused, invalid rule) is noted and the batch goes on. A
  failing command that concerns everything (no network, sign-in, settings, other changes staged in the rule folder)
  stops the batch: show the error line and the summary so far.
- If the rule folder is on another branch than the project's rule branch, stop and tell the user; never switch it.
