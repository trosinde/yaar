# Tasks: add-web-costs

Work on the branch `change/add-web-costs`, so plan and code are one pull request. Start after `add-web-reporting` is
merged, from the newest `main`.

## 1. Application layer
- [ ] 1.1 `ProjectWorkspace.Costs` (design D1). Verify: `ProjectWorkspaceCostTests` over synthetic usage records of the demo
  rule repository.
- [ ] 1.2 `CostService.Sum` with de-duplication by rule repository (D2). Verify: `CostSumTests` (two projects one repository,
  two repositories, unpriced calls named).

## 2. YAAR Web
- [ ] 2.1 Reporting › Costs: chart, years, months, rules of a month, rule development with planned rules, calls without price,
  data time (D3, D4). Verify: end-to-end test as project admin over the fake rule repository with stats records.
- [ ] 2.2 Downloads Markdown and CSV. Verify: `WebReportingTests` (content equals `CostReport` exports).
- [ ] 2.3 "Refresh" as a job (D5). Verify: `WebAppTests` – job queued, page shows the new data time afterwards.
- [ ] 2.4 Costs of all projects for server admins. Verify: end-to-end test with two projects on the same rule repository.
- [ ] 2.5 Rights (D6). Verify: `PermissionsTests`; end-to-end reviewer stage gets 403 on page and download, no side bar entry.
- [ ] 2.6 UI guideline: new pages in section 7 of `docs/design/ui-guideline.md`. Verify: `WebDesignTests`.

## 3. Docs and records
- [ ] 3.1 Manual chapter 16: costs in the browser, roles table row "Costs". Verify: `ManualTests`, docs check in CI.
- [ ] 3.2 Decision row (next free number): costs only for admins, server sum counts each rule repository once; roadmap row
  `13s add-web-costs`. Verify: docs check in CI.
- [ ] 3.3 PR description lists "Visible UI changes". Verify: present in the pull request.

## Workflow follow-up
- Owner check: compare Costs in the web with the manager for the same rule repository.
- After the merge: `/opsx:archive`, next change `add-web-train-parity`.
