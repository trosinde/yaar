# Proposal: add-web-reporting

**Status: planned.** Nothing is built yet; the owner implements it on his computer. Wave 2, change 2 of 4; needs
`add-web-cost-estimate` (merged) for the confirmation before "Review new pull requests".

## Why
`/reporting` in YAAR Web shows only "Reporting in the browser follows later." The concept gives reviewers the reports of
their projects, and the server is where several projects and people meet. The manager and `yaar report` (decision 90) already
have quality report, rule effectiveness and review coverage from `ReportingService`; the web does not use that service at all.

## What Changes
- **Reporting area in the browser** with the side bar entries Quality, Rule effectiveness and Coverage (Costs follows in
  `add-web-costs`). Same content and numbers as the manager and `yaar report … --format json`, from `ReportingService`.
- **Quality report**: period (default 90 days), "with open pull requests", rules "released" / "released and observe",
  "Compare periods", "Group by" path or team; cards, months, levels, by rule (incl. trend and "Fixed before merge"), most
  notable pull requests; download as Markdown and HTML. It reads saved reviews only and costs nothing.
- **Review new pull requests** for the quality report: only server admins and project admins, after the cost confirmation of
  `add-web-cost-estimate`, as a job of the container.
- **Rule effectiveness**: table per rule, readiness "From observe to released" (read only here; release and "Back to gym" come
  with `add-web-train-parity`), "Read comment threads" and "Collect statistics now" for admins.
- **Review coverage**: reviewer group, months, merged without a review of the group with YAAR findings.
- **Rights**: reviewers see the three reports of their projects; the server checks the role on every request.
- Not in the web: "Mine" (needs the mapping web account → Azure DevOps identity, comes with single sign-on).

## Capabilities

### New Capabilities
- none

### Modified Capabilities
- `web-client`: reporting in the browser for every role of a project; reviewing new pull requests for the report only by
  admins after confirmation.

## Impact
- `src/Yaar.Application`: `ProjectWorkspace` exposes plan, run and reports of `ReportingService` for one project; no new
  report logic in the web.
- `src/Yaar.Web`: `Reporting.razor` replaced by pages `Reporting/Quality.razor`, `Reporting/Effectiveness.razor`,
  `Reporting/Coverage.razor`, side bar `Components/Layout/ReportingSide.razor`; download endpoint for the export; job kind
  "quality" in `ReviewJobs`.
- Screens: new pages of YAAR Web following the manager boards NO-Report, "Rule effectiveness" and NO-Coverage of the design
  canvas "YAAR Fat Client – UI-Design" in the web frame of "Web · Night Ops mit Benutzerverwaltung"; Night Ops guideline
  `docs/design/ui-guideline.md` (decision 65).
- Tests: `Yaar.Application.Tests`, `Yaar.Web.Tests`, end-to-end stage "Reporting" in `tests/Yaar.Web.EndToEnd`.
- Docs: manual chapter 16 (roles table, new section "Reporting", remove "Reporting in the browser" from "What comes next"),
  README "In the browser".
