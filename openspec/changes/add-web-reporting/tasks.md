# Tasks: add-web-reporting

Work on the branch `change/add-web-reporting`, so plan and code are one pull request. Start after `add-web-cost-estimate`
is merged, from the newest `main`.

## 1. Application layer
- [ ] 1.1 `ProjectWorkspace`: quality plan, run, report, comparison, effectiveness and coverage through `ReportingService`
  (design D1). Verify: `ProjectWorkspaceReportingTests` with the demo project; numbers equal to `ReportingService` called
  directly.

## 2. YAAR Web pages
- [ ] 2.1 Side bar Reporting and routing: Quality, Rule effectiveness, Coverage; old placeholder removed. Verify: `WebAppTests`
  (every role with a role in the project sees the three entries).
- [ ] 2.2 Quality report with options in the address (D3), cards, months, levels, by rule, notable pull requests, compare and
  group by. Verify: end-to-end stage "Reporting" over the demo reviews; `WebReportingTests` for the parameter checks.
- [ ] 2.3 Downloads Markdown and HTML (D6). Verify: `WebReportingTests` (content equals `ToMarkdown`/`ToHtml`, reviewer of
  another project gets 403).
- [ ] 2.4 "Review new pull requests" for admins with the confirmation, job kind "quality" (D4). Verify: end-to-end test – no job
  before "Start", job done afterwards, report counts the new reviews; reviewer's direct post refused.
- [ ] 2.5 Rule effectiveness with readiness (read only) and admin actions (D5). Verify: end-to-end test as reviewer and admin.
- [ ] 2.6 Review coverage. Verify: end-to-end test over the fake Azure DevOps votes.
- [ ] 2.7 Same numbers as the command line. Verify: test that runs `yaar report quality --format json` logic and the page over the
  same saved reviews and compares reviewed, severe share and rows.
- [ ] 2.8 UI guideline: new pages in section 7 of `docs/design/ui-guideline.md`, `Reporting.razor` row replaced. Verify:
  `WebDesignTests`.

## 3. Docs and records
- [ ] 3.1 Manual chapter 16: section "Reporting", roles table, "What comes next" without reporting; README "In the browser".
  Verify: `ManualTests`, docs check in CI.
- [ ] 3.2 Decision row (next free number): reports computed from saved reviews, paid run only by admins after confirmation;
  roadmap row `13s add-web-reporting`. Verify: docs check in CI.
- [ ] 3.3 PR description lists "Visible UI changes"; screenshots come from the workflow "Screenshots". Verify: present in the
  pull request.

## Workflow follow-up
- Owner check: open the three reports as reviewer and as admin on his computer; compare one period with the manager.
- After the merge: `/opsx:archive`, next change `add-web-costs`.
