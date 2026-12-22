# Tasks: rerun-missing-rules

- [x] 1.1 `RuleRun.RuleVersion` and `Attempts`, written by the review (D1, D4). Verify: `ReviewerTests`, `ReviewScheduleMissingTests`; a saved review without the fields loads.
- [x] 1.2 `ReviewSchedule.Missing` (D2). Verify: `ReviewScheduleMissingTests` – new, changed, failed, other model, same model of another provider, changed severity only, not
      applicable, new commit, review without versions.
- [x] 1.3 Merge in `ReviewService.Save` (D3). Verify: tests for kept findings and decisions, removed rule, rule back in draft, new numbers, single-rule run,
      imported review.
- [x] 1.4 Record, budget and lines count only this run (D6). Verify: `ReviewWorkflowTests` (records of two rules, then one),
      `ReviewScheduleMissingTests` (today).
- [x] 1.5 Manager run, automatic run, quality report and command line with `--all` (D5). Verify: `ReviewWorkflowTests` (with the estimate), `ReviewCommandTests`,
      `ReviewPagesTests`; `DesignGuidelineTests` green.
- [x] 1.6 Limit of 3 in automatic runs (D4). Verify: `AutomationServiceTests` – fourth run leaves the rule out, a run by hand takes it, failures without
      tokens do not count.
- [x] 1.7 YAAR Web: schedule fetches the rules and asks per rule (D5). Verify: `ProjectWorkspaceTests` with a rule
      pushed after the review; existing web and end-to-end tests.
- [x] 1.8 Docs: manual chapters 8, 9, 13 and 15, web chapter, skills `yaar-review` and `yaar-review-batch`, `docs/architecture.md`, `docs/decisions.md`
      (next free number), roadmap row after `fix-lost-rule-answers`. Verify: `build/check-docs.py`, `ManualTests`.
- [ ] 1.9 Owner runs the review again on pull requests with failed rules. Verify: only these rules run and the cost fits; then changes one rule and
      sees only this rule run.
