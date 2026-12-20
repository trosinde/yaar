# Proposal: add-manager-reporting

## Why
Phase 5 of the YAAR Manager (roadmap 11e): the "Reporting" area with the three reports of the design boards –
quality report, rule effectiveness, review coverage. Source: project document "YAAR – Fat Client «YAAR Manager»",
phase 5, and the boards "Quality report", "Rule effectiveness", "Review coverage". Persons are not ranked (section 1
of the document).

## What Changes
- **Quality report**: pull requests of a period (completed ones by close date, open ones optional), which of them are
  new since the last report, "Review N new PRs · ≈ cost" with a question; completed ones are reviewed with the
  released rules, open ones with observe and released (so the finding queue keeps its observe findings); unchanged
  ones are skipped, so a stopped run continues. Shows released findings only: share of pull requests with critical or
  major, findings per pull request, cost, pull requests per month by worst finding, findings by level, hotspots by
  path, a table by rule (with confirmed share from the triage decisions), the most notable pull requests. Export as
  Markdown. "Fixed before merge" needs a review history per pull request and is shown as not measured yet.
- **Rule effectiveness**: per rule in review, from the saved reviews and the triage decisions on this computer:
  reviews, applicable, findings, decisions (posted, wrong, skipped), precision, cost; on request the states of the
  posted comment threads from Azure DevOps (fixed, won't fix, active). Marks: "ready for released", "noisy · back to
  gym", "works", "never applicable", "no finding". Readiness of an observe rule with "Release as released" and "Back
  to gym".
- **Thresholds** in `yaar.json` under `release` (global and per rule): `minPullRequests` (10), `minPrecision` (0.8),
  `noisyPrecision` (0.7). A hint only: releasing an observe rule as released that is not ready asks "release
  anyway?".
- **Review coverage**: completed pull requests of a period, those with a vote of the reviewer group (or, without a
  group, of anyone but the author), per month, and the pull requests merged without such a review where YAAR found
  critical or major, with their path. Comparing human comments with rules comes with roadmap 7.
- Core: Azure DevOps completed pull requests with reviewers, comment threads. Application: `ReportingService`.

## Capabilities

### New Capabilities
- `manager-reporting`: the three reports, thresholds, release question.

### Modified Capabilities
_None._

## Impact
- Code: `src/Yaar.Core/Review/AzureDevOps.cs`, `src/Yaar.Core/YaarConfig.cs`, `src/Yaar.Application/ReportingService.cs`,
  `ReviewService.cs`, `ReviewWorkflow.cs`, `src/Yaar.Manager.Core` (pages, release question), `src/Yaar.Manager` (views).
- Tests: application end to end with a fake Azure DevOps (completed pull requests, votes, threads); manager pages.
