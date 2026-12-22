# Tasks: rerun-missing-rules

- [ ] 1.1 `RuleRun.RuleVersion` and `Attempts`, written by the review (D1, D4). Verify: `ReviewerTests`; a saved review without the fields loads.
- [ ] 1.2 `ReviewSchedule.Missing` (D2). Verify: `ReviewScheduleTests` – new, changed, failed, other model, same model of another provider, changed severity only, not
      applicable, new commit, review without versions.
- [ ] 1.3 Merge in `ReviewService.Save` (D3). Verify: tests for kept findings and decisions, removed rule, rule back in draft, new numbers, single-rule run,
      imported review.
- [ ] 1.4 Record, budget and lines count only this run (D6). Verify: `AutomationServiceTests`, `CostReportTests`: a rerun of one of three rules adds one call.
- [ ] 1.5 Manager run, automatic run, quality report and command line with `--all` (D5). Verify: `ReviewWorkflowTests`, `ReviewCommandTests`, view model test of
      the estimate; `DesignGuidelineTests` green.
- [ ] 1.6 Limit of 3 in automatic runs (D4). Verify: `AutomationServiceTests` – fourth run leaves the rule out, a run by hand takes it, failures without
      tokens do not count.
- [ ] 1.7 YAAR Web: schedule fetches the rules and asks per rule (D5). Verify: web tests, end-to-end test with a rule added after the review.
- [ ] 1.8 Docs: manual chapters 8, 9, 13 and 15, web chapter, skills `yaar-review` and `yaar-review-batch`, `docs/architecture.md`, `docs/decisions.md`
      (next free number), roadmap row after `fix-lost-rule-answers`. Verify: `build/check-docs.py`, `ManualTests`.
- [ ] 1.9 Owner runs the review again on pull requests with failed rules. Verify: only these rules run and the cost fits; then changes one rule and
      sees only this rule run.
