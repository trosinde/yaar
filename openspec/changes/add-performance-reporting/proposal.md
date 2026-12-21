# Proposal: add-performance-reporting

**Status: planned** (owner, 2026-12-21). Slot: after 16d `add-assistant-setup`, before `add-web-sso`.

## Why
Costs are visible today, time is not. In a company with many projects the owner wants to see, besides the cost, how
fast the reviews run and which rules are worth their price: which rules are slow or expensive and which are candidates
for removal. A server admin and a project admin ask different questions, so they get different views.

## What Changes
- **Measure the time.** Every review records how long each rule took (model call including retries) and how long the
  whole run took; YAAR Web also records how long a job waited in the queue. Added to the usage record next to tokens and
  cost; older records have no time and say "no time recorded", never 0.
- **Project view – Reporting › Performance** (manager and YAAR Web, project admins):
  - Throughput: reviews and reviewed pull requests per day, week, month and year; pull requests completed in the period
    (from review coverage); mean and longest run time.
  - One row per rule: runs, mean and longest time, share of the run time, cost per review, findings, share of findings
    marked wrong in triage, last finding.
  - Marks: **removal candidate** (no finding in the last N reviews, or at least X % of its findings marked wrong) and
    **expensive** (top Y % by cost or by time). N, X and Y are settings of the project (defaults 50, 50 %, 10 %).
  - Value against cost: each rule placed by cost per review and confirmed findings, so expensive rules that find little
    stand out.
- **Server view – Admin › Performance** (YAAR Web, server admins): one row per project – pull requests per day, week,
  month and year, reviews, run time in total and mean, waiting time in the queue, cost, number of rules and of marked
  rules; sorted by run time. Same sum rule as Admin › Costs (projects of one rule repository counted once).
- Command line: `yaar report performance` with the same numbers as JSON for the pipeline and for own dashboards.

## Not in this change
- Removing or switching off rules automatically – the marks are a hint, the admin decides.
- Postgres or worker containers; the numbers are computed from the saved records like the other reports.
- Performance of the manager itself (UI timings stay in the diagnostic log).

## Impact
- Usage record (`UsageEntry`, `UsageRecord`): new optional fields for durations; old records stay readable.
- `ReportingService` / `ProjectWorkspace` in `Yaar.Application`: performance report and server overview.
- Manager: new Reporting page; YAAR Web: Reporting › Performance and Admin › Performance; UI guideline section 7.
- Manual chapters Reporting and YAAR Web administration; `docs/decisions.md` gets a decision when it is built.
