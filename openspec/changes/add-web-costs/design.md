# Design: add-web-costs

## Context
- `CostService.Overview(project, refresh, plannedRules, now, statsFolder)` builds `CostReport` from the usage records of the
  rule repository's stats branch plus records not collected yet; it caches reads for 5 minutes. All users of a rule repository
  are counted (manager and web alike), so a rule repository shared by two web projects shows the same costs twice.
- The manager page is `CostsPageView` with `CostsPageViewModel`; `CostReport.ToMarkdown` and CSV export exist (decision 90).
- `add-web-reporting` brings the Reporting area, its side bar and the download pattern.

## Goals / Non-Goals
**Goals:** the manager's cost page in the browser for admins; a server view for budgets over projects.

**Non-Goals:** budgets or limits; charging per person (never numbers per person); costs for reviewers.

## Decisions
- **D1 Workspace call.** `ProjectWorkspace.Costs(refresh, plannedRules)` calls `CostService.Overview` with the project's
  `stats` folder; nothing in the web reads usage records.
- **D2 Sum in the application layer.** `CostSum.Of(IEnumerable<(string Project, string RulesRepository, CostReport Report)>)`
  returns rows and a sum that counts every rule repository once; rows of a shared repository carry the names of the others.
  Alternative "sum the rows in the page" rejected: double counting and logic in the client.
- **D3 Selection in the address.** Selected year and month and planned rules are query parameters, validated on the server.
- **D4 Chart.** Bars per month with execution and training stacked, drawn as plain HTML/CSS bars like the quality report's
  months, colours from the tokens; no chart library.
- **D5 Refresh within the request.** "Refresh" reads the rule repository in the background of the request, like the manager;
  the page shows the data time. Changed while building: a job for one read was more than it needed; `CostService` keeps its cache
  of 5 minutes and falls back to the last data with a warning when the repository does not answer.
- **D6 Rights.** `Permissions.CanSeeCosts(projectId)` = server admin or project admin of that project; the server costs view =
  `CanManageServer`. Checked on every request and download.

## Risks / Trade-offs
- [First read of a large stats branch takes time] → job with state, cache of `CostService`, data time on the page.
- [Projects of other teams share a rule repository] → the mark tells why the numbers are equal; the sum stays correct.
