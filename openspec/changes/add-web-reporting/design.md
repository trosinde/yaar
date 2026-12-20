# Design: add-web-reporting

## Context
- `ReportingService` (`Yaar.Application`) has `PlanQuality`, `RunQuality`, `Quality`, `Compare`, `Effectiveness`, `Coverage`;
  `QualityReport.ToMarkdown/ToHtml`; `yaar report` uses the same calls (decision 90). They take a `Project` and a
  `YaarEnvironment`.
- YAAR Web works per project through `ProjectWorkspace`, which builds its own environment with the project's token, key and
  folders (`stats`, `reviews`, `cache` under `/data/projects/<name>`).
- Saved reviews in the web come from scheduled, webhook and manual reviews; decisions are in the database and shared to
  `triage/` (decision 106).
- Pages render on the server with forms; long work runs as jobs of `ReviewJobs` (one queue per project, decision 105).

## Goals / Non-Goals
**Goals:** the three reports in the browser with the manager's numbers; free reading for every role; paid reviews only for
admins after confirmation.

**Non-Goals:** costs and rule development (`add-web-costs`); release and "Back to gym" on effectiveness
(`add-web-train-parity`); "Mine" (single sign-on); comments ↔ rules in coverage (wave 3, stays in the manager).

## Decisions
- **D1 Reports through the workspace.** `ProjectWorkspace` gets `QualityPlan`, `Quality`, `Compare`, `Effectiveness`,
  `Coverage` that build the `Project` as it does for publishing and call `ReportingService`; the web never reads review files
  itself (decision 103, architecture tests).
- **D2 Computed when opened, not stored.** The plan proposed storing the last quality report per project so reviewers see it
  without cost. Reading saved reviews costs nothing (decision 90), so the page computes the report from the saved reviews on
  every request instead, in the background of the request. A reviewer therefore always sees the newest saved reviews, also those
  of the latest scheduled run. No cache: the reports read local files and one list of pull requests; add one only if a real
  project shows it is needed. One code repository at a time (**Repository**), because the reports of the application layer
  take one repository; a project with one repository shows no choice.
- **D3 Options in the address.** Period and options are query parameters (`/reporting/quality?from=…&to=…&open=1&scope=…&
  compare=1&group=team`), so a link shows the same report; the server validates every value and caps the period at 3 years.
- **D4 Review new pull requests as a job.** Kind "quality" in `ReviewJobs`, started only after the signed confirmation of
  `add-web-cost-estimate` with the plan's calls and USD; period and options are kept as text in the job's rule field, so the job
  survives a restart, plans again when it runs and calls `RunQuality`; progress on Jobs. Rights: `CanStartReview`.
- **D5 Effectiveness actions.** "Collect statistics now" queues the existing statistics job; "Read comment threads" calls
  `Effectiveness(threads: true)` in the background. Both admins only, because they use the project's token on the server.
- **D6 Downloads.** `GET /reporting/quality/export?format=md|html&…` with the same parameters and rights check; filename
  `yaar-quality-<project>-<from>-<to>.<ext>`. PDF stays the browser's print (decision of wave 1).
- **D7 Look.** Tables, cards and bars as on the manager boards, built from the existing CSS components (`card`, `list`,
  severity marks); severity colours from the tokens. Side bar Reporting: Quality, Rule effectiveness, Coverage.

## Risks / Trade-offs
- [Listing pull requests of a period asks Azure DevOps and can take seconds] → background loading with state, cache D2.
- [Reviewers could read pull request titles of the whole project] → they have a role in it and see the same titles in Review
  already.
