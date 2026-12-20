# Tasks: add-report-cli

- [x] 1.1 `ReportCommand` with quality, effectiveness, coverage and costs, period, format, out, `--project`. Verify: `ReviewCommandTests.Report_effectiveness_after_a_review_as_markdown_and_json`, `Report_refuses_wrong_options`.
- [x] 1.2 Markdown of rule effectiveness and review coverage in the application layer. Verify: same tests; `ReportingServiceTests` unchanged and green.
- [x] 1.3 Usage, manual chapters 13 and 15, decision 90, roadmap. Verify: `ManualTests.Every_yaar_command_exists`, docs check in CI.
- [ ] 2.1 Owner: `yaar report quality --project <own project>` gives the same numbers as the manager for the same period. Verify: owner confirms.
