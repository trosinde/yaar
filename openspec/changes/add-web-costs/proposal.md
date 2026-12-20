# Proposal: add-web-costs

**Status: planned.** Nothing is built yet; the owner implements it on his computer. Wave 2, change 3 of 4; needs
`add-web-reporting` (merged) for the Reporting area.

## Why
Each project of YAAR Web pays with its own API key so its costs can be charged (decision 81), but the web shows no cost at all.
The manager's Reporting › Costs (execution and training per month and year, projections, rule development) answers the
budget questions; project admins and server admins need the same in the browser, server admins also over all projects.

## What Changes
- **Reporting › Costs** for project admins (own projects) and server admins: the manager's cost page from `CostService` –
  monthly chart execution vs. training, years, months of the selected year, rules of the selected month, calls without price,
  projections for the running and the next year, section "Rule development and training budget" with "New rules planned for
  next year" and "Use in projection"; download as Markdown and CSV; "Refresh" reads the rule repository again.
- **All projects** for server admins: one table with the costs per project this month, this year and the projection, and the
  sum; projects that share a rule repository are counted once and marked.
- Reviewers neither see the entry nor get the page (403); the plan's separate page "Rule development" stays a section of Costs,
  as in the manager.

## Capabilities

### New Capabilities
- none

### Modified Capabilities
- `web-client`: costs per project for its admins and over all projects for server admins.

## Impact
- `src/Yaar.Application`: `ProjectWorkspace` exposes `CostService.Overview` with the project's stats folder; a small sum over
  several overviews with de-duplication by rule repository.
- `src/Yaar.Web`: `Reporting/Costs.razor`, `Admin/ServerCosts.razor` (or a section of `ServerOverview.razor`), side bar entry,
  download endpoint.
- Screens: manager boards "Reporting · Costs" and "Rule development" of the design canvas "YAAR Fat Client – UI-Design" in the
  web frame; "Server-Admin · Server und Last je Projekt" for the sum; Night Ops guideline `docs/design/ui-guideline.md`
  (decision 65).
- Tests: `Yaar.Application.Tests`, `Yaar.Web.Tests`, end-to-end tests.
- Docs: manual chapter 16 (section "Reporting", roles table).
