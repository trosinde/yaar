# Tasks: add-web-reporting

Work on the branch `change/add-web-reporting`, so plan and code are one pull request. Start after `add-web-cost-estimate`
is merged, from the newest `main`.

## 1. Application layer
- [x] 1.1 `ProjectWorkspace`: quality plan, run, report, comparison, effectiveness and coverage through `ReportingService`
  (design D1). Verify: `ProjectWorkspaceTests.Reports_of_a_code_repository_come_from_its_saved_reviews`.

## 2. YAAR Web pages
- [x] 2.1 Side bar Reporting and routing: Quality, Rule effectiveness, Coverage; old placeholder removed. Verify: end-to-end review stage (admin and reviewer open the three pages).
- [x] 2.2 Quality report with options in the address (D3), cards, months, levels, by rule, notable pull requests, compare and
  group by. Verify: end-to-end review stage over the demo review; `ReportQueryTests` for the parameter checks.
- [x] 2.3 Downloads Markdown and HTML (D6). Verify: end-to-end review stage downloads the HTML (status 200, title); only the person's chosen visible project is read.
- [x] 2.4 "Review new pull requests" for admins with the confirmation, job kind "quality" (D4). Verify: `ReportQueryTests.A_quality_job_keeps_its_options_through_text`; end-to-end reviewer sees no "Start"; the server refuses
  reviewers (`Refuse`).
- [x] 2.5 Rule effectiveness with readiness (read only) and admin actions (D5). Verify: end-to-end review stage as reviewer (no admin buttons) and admin.
- [x] 2.6 Review coverage. Verify: end-to-end review stage opens the page over the fake Azure DevOps.
- [x] 2.7 Same numbers as the command line: page and `yaar report` call the same `ReportingService` methods, nothing is counted in
  the web. Verify: `ArchitectureTests` (no report logic outside the application layer); owner compares one period.
- [x] 2.8 UI guideline: new pages in section 7 of `docs/design/ui-guideline.md`, `Reporting.razor` row replaced. Verify:
  `WebDesignTests`.

## 3. Docs and records
- [x] 3.1 Manual chapter 16: section "Reporting", roles table, "What comes next" without reporting; README "In the browser".
  Verify: `ManualTests`, docs check in CI.
- [x] 3.2 Decision row (next free number): reports computed from saved reviews, paid run only by admins after confirmation;
  roadmap row `13s add-web-reporting`. Verify: docs check in CI.
- [x] 3.3 PR description lists "Visible UI changes"; screenshots come from the workflow "Screenshots". Verify: present in the
  pull request.

## Workflow follow-up
- Owner check: open the three reports as reviewer and as admin on his computer; compare one period with the manager.
- After the merge: `/opsx:archive`, next change `add-web-costs`.
