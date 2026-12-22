---
name: yaar-gym
description: Measure, improve, classify and release a YAAR review rule in a rule repository. Use when the user wants to train, test, measure, classify or release a rule ("is this rule ready?", "measure DEMO-001", "release the rule").
---

# YAAR gym

Works in a rule repository (folder with `rules/`, `evaluation/expected-findings.md`, `yaar.json`). Runs the `yaar`
command line. Never pushes; never writes project data into this tool's repository.

## Steps

0. **Pick the rule.** If the user names none, show `yaar rules list --project <name>` exactly as printed and
   let them pick by number or id.
1. **Check the cases.** Read the rule's section in `evaluation/expected-findings.md`. It needs at least one bad case
   (`expect: finding`) and one good case (`expect: clean`). If one is missing, write a small synthetic one with the
   user, or add a file with
   `yaar gym add-case <root> <rule-id> --name "<name>" --expect clean|finding --file <path> --from <local file> [--line <n>]`.
   When the rule tells the model to read a file outside `applies_to`, at least one case must come from a pull request: in a
   synthetic case that file does not exist, so the gym would not show whether reading works. Say so when it is missing.
2. **Measure.** `yaar gym measure <root> <rule-id>` (the model set of `yaar.json` plus the rule's model; `--models a,b`
   to compare others). Run it in the foreground, never in the background: it prints one progress line per model call
   (`[7/40] model · case · run 3/5 · hit · 2.1 s · about 2 min left`), so the user sees it move. By default the
   cheapest model runs first and the next only if it fails; a model stops once it cannot pass. Use `--all` only when
   the user wants to compare all models. At the end show the
   view as it is: one line per model with boxes (■ hit, □ miss), percent, gate 1, cost, time.
   **Several rules at once:** only when the user asks. Start each measurement in the background with its output in a
   file, at most 3 at the same time (yaar refuses more). While they run, show `yaar gym status` unchanged every 30
   seconds or when the user asks; it has one row per measurement with progress, time left and state. When one is
   finished, show the end of its output file (the view).
3. **Improve when gate 1 fails.** Look at the missed runs in the result file (`evaluation/results/<rule-id>/…json`),
   ask first whether the model saw what it needs (`applies_to`, `Context`, files named in `Instructions`), then
   propose a concrete change to the rule text (Instructions, Fail when, Do not flag, Context, `applies_to`), let the user decide, then measure
   again. A finding on a good case is a false positive: sharpen `Do not flag`.
   For more than a quick fix, use `yaar-gym-improve` (overlap, what the model sees, too specific or too general, synthetic cases).
4. **Classify.** `yaar gym classify <root> <rule-id>`. Show the proposed level and severity, the reason and the similar
   rules. Ask the user to confirm or change them.
5. **Release.** For a rule not checked in this session run `yaar-rule-check` first. 🔴 stops the release, also when the measurement
   passed; go to step 3. 🟡 is shown, the user decides. Ask for the status: `observe` (local only, for complex rules first) or `released`. Then
   `yaar gym release <root> <rule-id> --status <status> --level <level> --severity <severity>`. It checks gate 1 and
   gate 2, writes the rule's `## Examples` from its synthetic bad and good case and commits the rule file and the result
   file locally. `released` needs both synthetic cases with code; when one is missing, use `yaar-examples`. Report the
   commit message; tell the user to push themselves. Afterwards offer `yaar-wiki` to update the rule's wiki page.

## Rules

- Ask before every command that costs money (measure, classify) and say the estimated number of model calls
  (models × cases × runs).
- Never change `status`, `model`, `level` or `severity` by hand; use `yaar gym release`.
- If a command fails, show its error line and stop.
