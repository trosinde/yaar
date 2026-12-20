# Tasks: add-web-cost-estimate

Work on the branch `change/add-web-cost-estimate`, so plan and code are one pull request. Start from the newest `main`.

## 1. Estimate in the application layer
- [x] 1.1 `CostEstimate` record and estimate method for review and gym calls (design D1, D2). Verify: `CostEstimateTests` in
  `Yaar.Application.Tests` over synthetic saved reviews and gym results – mean per call, per-model gym price, no priced call →
  `Usd` null and the fallback text, unpriced calls named.
- [x] 1.2 `ReportingService.PlanQuality` uses the shared method. Verify: existing quality-plan tests unchanged and green.
- [x] 1.3 `ProjectWorkspace`: estimate for a review of pull requests, for a measurement of one rule, and today's cost of the
  project (D4). Verify: `ProjectWorkspaceTests.Estimates_and_today_come_from_the_projects_own_reviews`.

## 2. YAAR Web
- [x] 2.1 Signed confirmation (D3): sign and verify selection, kind, project, user, 10 minutes. Verify: `ConfirmationsTests`
  (changed selection, other user, expired, other project → refused).
- [x] 2.2 Review: "Review selected" shows the estimate card, "Start" queues, "Cancel" queues nothing. Verify: end-to-end test in
  `ReviewTests` (estimate text, no job before "Start", jobs after).
- [x] 2.3 Train and gym page: "Measure" with the same confirmation. Verify: end-to-end test in `GymTests`.
- [x] 2.4 To do: card "Today" for admins only. Verify: end-to-end `ReviewTests` (admin sees it, reviewer does not).
- [x] 2.5 Without model access nothing of this is shown (decision 87). Verify: end-to-end test of the project without a key.
- [x] 2.6 UI guideline: confirmation card and card "Today" listed in section 7 of `docs/design/ui-guideline.md` if they are new
  components – they are not: existing `card` only, rows of Review, Train and To do updated. Verify: `WebDesignTests`.

## 3. Docs and records
- [x] 3.1 Manual chapter 16: estimate before a review and a measurement, card "Today". Verify: `ManualTests`, docs check in CI.
- [x] 3.2 Decision row with the next free number in `docs/decisions.md`; roadmap row `13r add-web-cost-estimate` (after 13q).
  Verify: docs check in CI.
- [x] 3.3 PR description lists "Visible UI changes". Verify: present in the pull request.

## Workflow follow-up
- Owner check: one review by hand on his computer, estimate shown and plausible against the cost page.
- After the merge: `/opsx:archive`, next change `add-web-reporting`.
