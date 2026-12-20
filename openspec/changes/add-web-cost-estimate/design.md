# Design: add-web-cost-estimate

## Context
- Reviews: `ReviewWorkflow.Estimate(selection, pullRequests)` returns rules, pull requests and the most calls; the manager shows
  "At most N model calls …" without USD (`ReviewPages.cs`). `ReportingService.PlanQuality` turns calls into USD with the mean
  cost of the project's saved review runs.
- Gym: `TrainService.Untested` counts cases × gym models × runs; gym results carry `costUsd` per run (`GymMeasure`, `GymReport`).
- Today: `ReportingService.Pulse` gives today's review cost and calls for the manager's To do (change add-todo-report-tiles).
- YAAR Web renders on the server with plain forms (`EditForm`, `method="post"`), no interactive circuit. A two-step form is the
  natural confirmation.
- Decision 43: logic in `Yaar.Application`; decision 87: without model access nothing that calls a model is shown.

## Goals / Non-Goals
**Goals:** one estimate for review, single-rule measurement and (later changes) quality report and "Measure untested"; a
confirmation the server checks; today's cost per project.

**Non-Goals:** budgets or limits in the web (the manager keeps its budget, decision 104); the manager's screens; webhook and
scheduled reviews (they start without a person and stay as they are).

## Decisions
- **D1 One estimate in the application layer.** A record `CostEstimate(int Calls, decimal? Usd, int Basis)` and a method that
  takes a project and the planned calls of a kind (review or gym, and for gym the models). USD = calls × mean cost per call of
  the project's own priced calls of the same kind; for gym, per model when that model has priced runs, else the mean of all
  gym runs. `Basis` = number of calls the mean rests on; 0 means no USD. Claude Code may refine the formula (for example price
  list × mean tokens per call) and records it here. Alternative "price list only" was rejected: tokens per call differ too much
  between rules, own history is closer.
  `ReportingService.PlanQuality` uses the same method afterwards, so the quality report and the web show the same number.
- **D2 Text in one place.** The text "At most N model calls · about X USD" and the fallback "no cost data yet – the first runs
  set it" come from the record, so web and manager say the same. Unpriced calls (Copilot models, missing prices) are counted and
  named, never 0 (decision 95).
- **D3 Two-step form, checked on the server.** First submit ("Review selected", "Measure") computes the estimate and renders a
  confirmation card with the selection in hidden fields and a signature: HMAC over project id, kind, sorted selection and user id
  with the ASP.NET Data Protection key of the container, valid 10 minutes. "Start" verifies signature, rights and that the
  selection still exists, then queues. An invalid or old signature shows the estimate again. No server-side state per user.
  Alternative "JavaScript confirm()" rejected: no number from the server and nothing checked.
- **D4 Today.** `ProjectWorkspace.Today` gives the cost and calls of today's saved reviews (`ReportingService.Pulse`, as the
  manager's To do tile). Gym runs are not in it: they write no usage record per call, and the cost page has them. Shown on To
  do only to `CanEditProject`. Deviation from the proposal ("reviews and gym"), decided while building.
- **D5 Look.** The confirmation is a `card` with the primary button "Start" and a plain "Cancel" link back; no new colours or
  components beyond the guideline. If a new component is needed it goes into `docs/design/ui-guideline.md` first.

## Risks / Trade-offs
- [Few earlier calls give a rough mean] → the text says "about" and names the basis in a hint ("from 12 earlier calls").
- [Admin double-clicks "Start"] → the queue already refuses a second measurement of the same rule; reviews of the same pull
  request at the same commit are skipped by `ReviewSchedule` (decision 104).
