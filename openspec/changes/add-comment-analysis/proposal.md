# Proposal: add-comment-analysis

## Why
Decision 118: finding rule candidates from review comments must work without OpenCode, in the YAAR Manager and in YAAR
Web. Today the manager only collects the comments and hands them to the skill `yaar-rule-discovery` in OpenCode; YAAR
Web has no new rules at all. Roadmap 16b, first in the order of 2026-12-21.

## What Changes
- **`CommentAnalysisService`** in `Yaar.Application`: reads the collected comments with the project's model access in
  packages, writes one English problem sentence, category and level per comment, groups them into candidates and checks
  each against the existing rules. Cost estimate before, results kept locally without names.
- **Candidates**: above the thresholds of `discovery` in `yaar.json` and covered by no rule → preselected; covered by a
  rule → "Add N as cases"; below the thresholds → folded "single comments". "Skip" writes to `evaluation/discovery.md`
  and the candidate does not come back.
- **"Create N drafts and measure"**: one English draft rule per chosen candidate from the rule template, the best one to
  three comments as gym cases, measurement with the cheapest gym model.
- **Command line**: `yaar rules discover analyze`, `yaar rules discover create`, `yaar rules discover skip`.
- **Manager**, Train › New rules: "Find candidates · ≈ N USD" next to "Find candidates in OpenCode", candidates table.
- **YAAR Web**, Train › New rules (new page, admins of the project only): same table, analysis as a job in the container
  after the estimate card. No OpenCode button.
- The skill `yaar-rule-discovery` calls `yaar rules discover analyze` instead of reading the comments itself.

## Not in this change
- Coverage "comments vs rules" in Reporting (lücke A3) – own change.
- Improving a rule (16c `add-rule-improve`).

## Impact
- Capability `rule-discovery`. `Yaar.Application` (new service), `Yaar.Cli`, `Yaar.Manager.Core`/`Yaar.Manager`
  (New rules), `Yaar.Web` (new page, side bar Train), skill, manual chapters, UI guideline section 7 (planned screen
  becomes built), Fat Client and web boards "Neue Regeln" get "umgesetzt".
