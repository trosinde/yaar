---
name: yaar-gym-improve
description: Improve a YAAR rule that fails gate 1 in the gym, step by step. Use when a measured rule does not pass ("DEMO-001 does not pass, improve it", "why does the rule miss?", "make the rule pass the gym"). Not for trying a rule on one pull request (yaar-improve) and not for writing a new rule.
---

# YAAR gym improvement

Works in a rule repository. Runs the `yaar` command line. Never pushes, never posts to a pull request, never writes
project data into this tool's repository. Whether a cheaper or another model would do is not asked here: the gym
already measures several models (`yaar-gym`).

## Steps

0. **Rule and measurement.** If the user names no rule, show `yaar rules list --project <name>` exactly as printed
   and let them pick. Show `yaar gym show <rule-id> --project <name>` unchanged. Without a measurement, offer
   `yaar-gym` first and stop. Read the rule file, its section in `evaluation/expected-findings.md`, its
   feedback from reviews in `evaluation/feedback/<rule-id>/` (`finding`: what the rule said, `reason`: why that was wrong), the case files and
   the runs of the latest result file (`evaluation/results/<rule-id>/…json`: per case and run hit or miss and the
   findings). Read `evaluation/results/<rule-id>/improvements.md` if it exists: do not propose again what was tried.
1. **Overlap.** Does another rule find the same problem? Compare with the rules of the same category and with the
   `Similar:` line of `yaar gym classify` (costs one model call; ask first). If yes, propose to merge the two rules or
   to retire one (`status: deprecated`, set by the user); the user decides. Do not tune a rule that duplicates another. Stop here when the user agrees.
2. **Too specific or too general?** Decide from the runs and say which run shows it:
   - too specific: the rule hangs on names, files or wording the case does not have; misses on the bad case, the
     findings do not mention the problem at all. Fix: describe the core of the problem instead of the single example.
   - too general: findings at the wrong place, vague findings, a finding on a good case (false positive), hits only by
     chance. Fix: clear `Fail when` criteria, a sharper `Do not flag`, one counterexample. Start from the `reason` lines
     of the feedback: several with the same reason are one missing `Do not flag`.
   Propose the change to the rule text as a diff (Instructions, Fail when, Do not flag); edit only after the user
   agreed.
3. **The case is the problem.** If neither applies: is the expected finding unambiguous, is the case typical, is there
   only one bad case? Then write synthetic cases with the user and add them with
   `yaar gym add-case <root> <rule-id> --name "<name>" --expect finding|clean --file <path> --from <local file> [--line <n>]`:
   at least one case that clearly has the problem and, where possible, a similar one without it (`--expect clean`,
   against false positives). Name them `synthetic …`. Synthetic code only, never project data.
4. **Measure again.** As in `yaar-gym`: ask first with the number of model calls, run `yaar gym measure` in the
   foreground, cheapest model first. Show the view before and after. Gate 1 still fails: back to step 2 with the new
   runs, at most three rounds, then let the user decide (go on, retire the rule, change the case).
5. **Usage statistics**, when the rule was used in reviews: `yaar stats show <root>`. A rule that never finds
   anything, or only false positives, is a candidate to retire instead of improving; say so. Without data for the rule
   skip this step in one sentence.
6. **Record the attempt.** Append to `evaluation/results/<rule-id>/improvements.md` one line per round: date, finding
   of steps 1–3, what changed, gate 1 before and after. Do not commit; `yaar gym release` (in `yaar-gym`) commits rule
   and result, the user commits this file with it or pushes themselves.

## Rules

- Keep the output short: tables and the unchanged `yaar` views, no long text.
- Never change `status`, `model`, `level` or `severity` yourself. Release only when the user says so, through
  `yaar-gym`; retiring a rule is the user's own edit.
- If a command fails, show its error line and stop.
- If a command reports that the rule folder is on another branch, tell the user to switch it; never switch it yourself.
