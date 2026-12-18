---
name: yade-gym
description: Measure, improve, classify and release a YADE review rule in a rule repository. Use when the user wants to train, test, measure, classify or release a rule ("is this rule ready?", "measure DEMO-001", "release the rule").
---

# YADE gym

Works in a rule repository (folder with `rules/`, `evaluation/expected-findings.md`, `yade.json`). Runs the `yade`
command line. Never pushes; never writes project data into this tool's repository.

## Steps

0. **Pick the rule.** If the user names none, show `yade rules list --project <name> --table` exactly as printed and
   let them pick by number or id.
1. **Check the cases.** Read the rule's section in `evaluation/expected-findings.md`. It needs at least one bad case
   (`expect: finding`) and one good case (`expect: clean`). If one is missing, write a small synthetic one with the
   user, or add a file with
   `yade gym add-case <root> <rule-id> --name "<name>" --expect clean|finding --file <path> --from <local file> [--line <n>]`.
2. **Measure.** `yade gym measure <root> <rule-id>` (the model set of `yade.json` plus the rule's model; `--models a,b`
   to compare others). Show the view as it is: one line per model with boxes (■ hit, □ miss), percent, gate 1, cost, time.
3. **Improve when gate 1 fails.** Look at the missed runs in the result file (`evaluation/results/<rule-id>/…json`),
   propose a concrete change to the rule text (Instructions, Fail when, Do not flag), let the user decide, then measure
   again. A finding on a good case is a false positive: sharpen `Do not flag`.
4. **Classify.** `yade gym classify <root> <rule-id>`. Show the proposed level and severity, the reason and the similar
   rules. Ask the user to confirm or change them.
5. **Release.** Ask for the status: `observe` (local only, for complex rules first) or `released`. Then
   `yade gym release <root> <rule-id> --status <status> --level <level> --severity <severity>`. It checks gate 1 and
   gate 2 and commits the rule file and the result file locally. Report the commit message; tell the user to push
   themselves.

## Rules

- Ask before every command that costs money (measure, classify) and say the estimated number of model calls
  (models × cases × runs).
- Never change `status`, `model`, `level` or `severity` by hand; use `yade gym release`.
- If a command fails, show its error line and stop.
