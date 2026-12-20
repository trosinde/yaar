---
name: yaar-gym-results
description: Show the gym results of a YAAR rule again. Use when the user asks for the result of a measurement or the gym view of a rule ("show the gym results of API-001", "what did the last measurement of DEMO-001 say?", "earlier measurements of API-001").
---

# YAAR gym results

Runs the `yaar` command line and shows its output. Costs nothing: no model is called.

## Steps

1. **Project and rule.** If the user names no project, run `yaar projects` and ask which one. If the user names no
   rule, run `yaar rules list --project <name>`, show it unchanged and let them pick by number or id.
2. **Last measurement.** `yaar gym show <rule-id> --project <name>`. Show the output exactly as printed, as Markdown
   and not in a code block, so the table renders: two lines (rule, date, cases, runs, gate 1; result file), one table
   with one row per model (boxes per case: ■ hit, □ miss; total percent; gate 1; cost in USD; mean time), then total
   cost and proposal. Do not summarize it and do not build your own tables.
3. **Earlier measurements**, only when asked or when the output says there are older ones and the user wants them:
   `yaar gym show <rule-id> --project <name> --list` (one line per measurement, newest first).
4. **Explain only on request.** ■ on a bad case means the rule found the problem, on a good case that it stayed quiet.
   `unknown` cost means the model has no price in the model settings file; `≈` means the cost was computed from
   today's prices because the measurement had none. Then offer the next step: improve and
   measure again, or classify and release (`yaar-gym`).
