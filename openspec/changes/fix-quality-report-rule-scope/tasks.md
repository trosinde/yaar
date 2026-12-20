# Tasks: fix-quality-report-rule-scope

## 1. Service
- [ ] 1.1 `QualityScope` (Released, ReleasedAndObserve) in `ReportingService`; default ReleasedAndObserve when no enabled released rule exists. Verify: `ReportingServiceTests.Quality_scope_defaults_to_observe_without_released_rules`.
- [ ] 1.2 "Covered" = saved review at the current commit ran every enabled rule of the scope (or it did not apply); `PlanQuality` lists per pull request the missing rules, `RunQuality` runs only those and merges them into the saved review. Verify: `ReportingServiceTests.Quality_reuses_the_review_run_and_reviews_only_missing_rules`.
- [ ] 1.3 Empty scope: no plan, no run, report flagged "no rule in scope". Verify: `ReportingServiceTests.Quality_with_released_scope_and_no_released_rule_reviews_nothing`.
- [ ] 1.4 `QualityReport` keeps the findings of the scope, the observe share and the count of pull requests reviewed only at an older commit; header and tile use the same count. Verify: `ReportingServiceTests.Quality_counts_reviewed_the_same_in_header_and_tile`, `Quality_marks_observe_findings`.
- [ ] 1.5 Markdown and HTML export name the scope and mark observe rules. Verify: `ReportingServiceTests.Quality_export_names_the_scope`.

## 2. Command line
- [ ] 2.1 `yade report quality --with-observe`. Verify: `ReportCommandTests.Quality_with_observe_counts_observe_findings`.

## 3. Manager
- [ ] 3.1 Scope choice in the filter row, notices for "no released rule yet" and "no rule in scope", observe marks, "reviewed at an older commit", reasons in empty sections (board "Reporting · Quality report"). Verify: `ReportingPagesTests.Quality_report_shows_observe_findings_when_no_rule_is_released`, `Quality_report_explains_empty_sections`.
- [ ] 3.2 UI guideline: `CleanBrush` real green distinct from `AccentBrush`, `MajorBrush` real yellow; changed in `docs/design/tokens.json` and `docs/design/ui-guideline.md` together, contrast pairs kept. Verify: `DesignGuidelineTests`.

## 4. Docs and plan
- [ ] 4.1 Owner decision (scope, covered, colours) in `docs/decisions.md`, roadmap row, manual chapter 10 and README reporting section. Verify: docs check in CI (`build/check-docs.py`).
