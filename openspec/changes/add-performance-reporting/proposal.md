# Proposal: add-performance-reporting

**Status: built** (owner, 2026-12-21; decision 122). Slot: after 16d `add-assistant-setup`, before GitHub and `add-web-sso`.

## Why
Costs are visible today, time is not. In a company with many projects the owner wants to see, besides the cost, how
fast the reviews run and which rules are worth their price: which rules are slow or expensive and which are candidates
for removal. A server admin and a project admin ask different questions, so they get different views.

## What Changes
- **Measure the time.** Every review records how long each rule took (model call including retries) and how long the
  whole run took. Added to the usage record next to tokens and cost; older records have no time and say "no time
  recorded", never 0. The waiting time in the queue of YAAR Web comes with `add-web-workers` (the jobs live in memory
  until then).
- **Project view – Reporting › Performance** (manager and YAAR Web, project admins):
  - Throughput: reviews and reviewed pull requests per day, week, month and year; mean and longest run time; cost.
  - One row per rule over the last year: runs, mean and longest time, share of the run time, cost per run, findings,
    last finding.
  - Marks: **removal candidate** (no finding in the last 50 runs) and **expensive** (costliest or slowest tenth of the
    rules). Fixed thresholds for now; settings in `yaar.json` when the numbers show they are needed.
  - Share marked wrong stays in Rule effectiveness, completed pull requests in Review coverage: no second copy here.
- **Server view – Admin › Performance** (YAAR Web, server admins): one row per project – pull requests per day, week,
  and year, reviews, run time in total and mean, cost, number of marked rules; sorted by run time. Projects of one rule
  repository share their statistics and are marked.
- Command line: `yaar report performance` with the same numbers as JSON for the pipeline and for own dashboards.

## Not in this change
- Removing or switching off rules automatically – the marks are a hint, the admin decides.
- Postgres or worker containers; the numbers are computed from the saved records like the other reports.
- Performance of the manager itself (UI timings stay in the diagnostic log).

## Impact
- Usage record (`UsageEntry`, `UsageRecord`): new optional fields for durations; old records stay readable.
- `PerformanceReport` in `Yaar.Core`, `PerformanceService` (records read through `CostService`) and
  `ProjectWorkspace.Performance` in `Yaar.Application`.
- Manager: new Reporting page; YAAR Web: Reporting › Performance and Admin › Performance; UI guideline section 7.
- Manual chapters Reporting and YAAR Web administration; decision 122.
