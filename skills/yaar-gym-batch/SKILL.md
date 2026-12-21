---
name: yaar-gym-batch
description: Work through several YAAR rules in one go - measure each rule that is not tested yet, release it as observe with the model that passed, then go on to the next rule without asking. Use when the user wants to train, measure or release a whole set, category or list of rules ("work through the rules of demo", "measure all untested rules and set the good ones to observe").
---

# YAAR gym batch

Works in a YAAR project (rule repository with `rules/`, `evaluation/expected-findings.md`, `yaar.json`). Runs the
`yaar` command line, one rule after the other, in the foreground. Never pushes; never writes project data into this
tool's repository. For one rule with discussion (improving the text, classifying) use `yaar-gym` instead.

## Steps

1. **Project.** If the user names no project, run `yaar projects` and ask which one.
2. **Rules.** Run `yaar rules list --project <name>` and show it unchanged (Markdown, not in a code block).
   The batch is every rule whose **Next** is `measure` (status draft, enough cases) or ends with
   `measure again (older prompt)` (any status: measure only, keep its status), unless the user narrows it to a
   category, a set, row numbers or ids. Rules whose Next is `add cases` cannot be measured yet: list them as skipped.
3. **One confirmation for the whole batch.** Say which rules, in which order, and the most model calls it can take:
   for each rule (gym models in `yaar.json` + the rule's own model) × its cases × 5 runs; the real number is usually
   much lower, because the cheapest model runs first and the next only when it fails. Ask once: start? After the yes,
   do not ask again until the batch is done.
4. **Per rule, in order:**
   0. **Check.** `yaar-rule-check` as final check, without questions. 🔴: neither measure nor release it, note the quoted point and go
      on – an older measurement that passed does not count for a rule that cannot work. 🟡 and 🟢: go on.
   1. **Measure.** If **Measured** already shows `✓ <model>` (a model passed before), try the release first
      (step 3) and measure only when it is refused as `measurement is older than …`. Otherwise
      `yaar gym measure --project <name> <rule-id>`. Run it in the foreground, never in the background; it prints
      progress lines.
   2. **Show the details – after every rule, passed or not, without being asked.** Run
      `yaar gym show <rule-id> --project <name>` and show its output exactly as printed, as Markdown and not in a code
      block, so the table renders: the line with rule, date, cases and runs; one row per model with the boxes per case
      (■ hit, □ miss, × not run), total percent, gate 1, cost in USD and mean time; below it total cost, failed runs,
      notes and the proposal. Never replace it with your own summary.
   3. **A model passed** (`Proposal: <model>`):
      `yaar gym release --project <name> <rule-id> --status observe --model <model>`. It checks gate 1 and gate 2 and
      makes a local commit; show its line (`Release <rule-id> as observe with <model> (gate 1 …, gate 2 …)`). Do not
      pass level or severity: the rule keeps its own; classifying is part of the later step to `released`.
   4. **It did not pass or was stopped** – the rule stays unchanged. Below the table, in two or three lines:
      **why** (quote the line that says it) and **what would help**, read from the table and the result file
      (`evaluation/results/<rule-id>/…json`, the newest):
      - `Proposal: none (no model passed gate 1)`: name the bad case with too few ■ for the best model. Help:
        first check whether the model got what it needs – does the file of the case match `applies_to`, does the rule name
        every file it has to read? If not, that is the cause, and neither wording nor a stronger model helps. If
        yes: make `Fail when` and `Instructions` more concrete for that case, or try a stronger model (`--models <id>`).
      - □ on a good case (a finding where the code is correct; release then says `gate 2 failed: …`): name the case.
        Help: sharpen `Do not flag` for exactly that situation.
      - `incomplete` or × boxes (`some runs could not reach the model`): quote the failed-run line (status, budget,
        network, time-out). Help: check budget, sign-in or network, then measure again. If two rules in a row are
        incomplete, the model source is down: stop the batch and say so.
      - `measurement is older than …`: the rule or its cases changed after the measurement. Help: measure again.
      - any other refusal or error: quote its line.
      Do not change the rule text in the batch; the user improves it later with `yaar-gym`.
   5. Go straight on to the next rule.
5. **Summary.** One table: `#`, `Rule`, `Result` (observe with <model> / no model passed / incomplete / refused: … /
   skipped: add cases / skipped: failed the check), `Why / what would help` (the short reason from step 4.4, empty when released), `Commit`. Then:
   - rules that did not pass: improve them one by one with `yaar-gym`;
   - push the rule repository yourself (`git push`), so the others get the released rules;
   - `yaar rules list --project <name>` shows the new states.

## Rules

- Never change `status`, `model`, `level` or `severity` by hand; only `yaar gym release` does.
- One measurement at a time. Measure several rules in parallel only when the user asks (at most 3, see `yaar-gym`).
- A failing command that concerns one rule (gate, release refused, invalid rule) is noted and the batch goes on. A
  failing command that concerns everything (no network, sign-in, settings, other changes staged in the rule folder)
  stops the batch: show the error line and the summary so far.
- If the rule folder is on another branch than the project's rule branch, stop and tell the user; never switch it.
