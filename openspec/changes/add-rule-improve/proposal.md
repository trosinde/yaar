# Proposal: add-rule-improve

## Why
Decision 118: improving a rule that fails the gym must work without OpenCode, in the YAAR Manager and in YAAR Web. Today
only "Improve in OpenCode" with the skill `yaar-gym-improve` exists, and only in the manager. Roadmap 16c, second in the
order of 2026-12-21.

## What Changes
- **`RuleImproveService`** in `Yaar.Application`: one model call with the default model of `yaar.json` reads the rule
  file, its cases (with feedback from reviews), the newest gym result, earlier attempts (`improvements.md`) and the other
  rules of the category, and goes through the steps of `yaar-gym-improve`: overlap → too narrow or too broad → the case.
  The proposal: new Instructions, Fail when and Do not flag as a diff, and one synthetic case. Kept locally until accepted.
- **Accept** writes the rule text (restored when it does not load) and the case, records the round in
  `evaluation/results/<rule>/improvements.md`; then the gym measures again. **Reject · go to step 3** keeps the text and
  asks for a case only. **Reject** drops the proposal. At most three rounds since the last measurement that passed gate 1;
  then the person decides.
- **Command line**: `yaar rules improve <root> <rule-id> [--case-only] [--yes] | --show | --accept | --reject`.
- **Manager**: "Improve · ≈ N USD" next to "Improve in OpenCode" on the rule detail, with the proposal panel; "Improve" on
  the ending of the gym opens it.
- **YAAR Web**: "Improve" on the results page of a rule (admins of the project) after the estimate card, as a job; the
  proposal with "Accept and measure again", "Reject · go to step 3", "Reject".

## Not in this change
- Merging two rules or retiring one: the proposal names the overlap, the person acts.
- "Improve" in the rules list of the manager; the next step there stays "Improve in OpenCode".

## Impact
- Capability `rule-improvement`. `Yaar.Application` (new service, workspace), `Yaar.Cli`, `Yaar.Manager.Core`/`Yaar.Manager`
  (rule detail, gym), `Yaar.Web` (results page of a rule, jobs). Manual chapters 7, 13, 16, a decision.
