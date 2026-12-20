# Proposal: add-web-cost-estimate

**Status: planned.** Nothing is built yet; the owner implements it on his computer. Wave 2, change 1 of 4
(`add-web-cost-estimate` → `add-web-reporting` → `add-web-costs` → `add-web-train-parity`), each its own pull request.

## Why
YAAR Web starts paid work without saying what it costs: "Review selected" and "Measure" queue a job at once, and no page of
`src/Yaar.Web` shows a number in USD. The manager at least counts the model calls before a review and asks before "Measure
untested"; the quality report already estimates USD from the project's own calls. Admins of a project pay from the project's
own API key (decision 81), so they need the price before they click and the money spent today after.

## What Changes
- **One estimate for every client** in `Yaar.Application`: most model calls of a planned run and an estimate in USD from
  the project's own earlier calls. Without earlier calls there is no USD figure, and the page says so; never 0.
- **Confirm before paying** in YAAR Web: "Review selected" and "Measure" (rules list and gym page) first show the estimate
  with "Start" and "Cancel"; only "Start" queues the job. The server checks again that the confirmation belongs to the same
  selection.
- **Today in the project**: admins of a project see on To do what the project's reviews cost today, with the number of
  model calls (gym runs are on the cost page). Reviewers do not see money.
- The manager keeps its pages; it may use the shared estimate where it shows calls today (no new screen there).

## Capabilities

### New Capabilities
- none

### Modified Capabilities
- `web-client`: starting a review by hand or a measurement asks for confirmation of the estimated cost; To do shows today's
  cost for admins of the project.

## Impact
- `src/Yaar.Application`: estimate service (or `CostService` extended), `ProjectWorkspace` exposes it per project.
- `src/Yaar.Web`: `Review.razor`, `Train.razor`, `RuleGym.razor`, `Todo.razor`; a small confirmation component in
  `Components/Layout`.
- Screens: Review, Train, gym page and To do of YAAR Web change. Boards of the design canvas "YAAR Web-Client – UI-Design",
  page "Web · Night Ops mit Benutzerverwaltung" (Review im Web) and "To do" of "YAAR Navigation"; Night Ops guideline
  `docs/design/ui-guideline.md` (decision 65).
- Tests: `Yaar.Application.Tests`, `Yaar.Web.Tests`, end-to-end tests in `tests/Yaar.Web.EndToEnd`.
- Docs: manual chapter 16 (YAAR Web), README section "In the browser" if it names starting reviews.
