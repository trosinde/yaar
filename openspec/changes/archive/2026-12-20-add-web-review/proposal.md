# Proposal: add-web-review

## Why

Phase 2 of YAAR Web (concept `docs/konzept/yaar-web-client.md`, decision 81): reviewers and architects go through the
findings of their projects in the browser. Owner decision (19.12.2026): reviewers never start a review – every review by
hand costs money, especially on pull requests that were reviewed already. They see the results of scheduled reviews (and
of webhook reviews, phase 4); only admins of a project start one by hand.

## What Changes

- **Application layer**: `ProjectWorkspace` – the workflows of one project with its own token and API key: rule folder
  (clone and update), model settings, open pull requests of all code repositories, review and save, saved reviews,
  posting, false positives. `GitRunner` takes an environment of its own, so git uses the project's token as access header
  (`YaarEnvironment` passes it on).
- **Jobs in the container**: reviews run in a queue of the server, one after the other, also when the browser is closed;
  page "Jobs" with state and step, reloading itself while one runs.
- **Scheduled reviews**: per project "Review new pull requests and new commits automatically" with an interval (off by
  default); a pull request whose current commit has a saved review is skipped.
- **Pages**: Review › Open pull requests (findings by severity, decided count, "Review selected" only for admins of the
  project, refused on the server for everybody else), Last run, Findings (Post, Wrong with a reason, Skip), Jobs. To do
  counts the undecided findings and links to them.
- **Data**: table `FindingDecisions`, column `Projects.AutoReview`; a database of phase 1 is upgraded at the start.
- **End-to-end tests**: a fake Azure DevOps and a fake model endpoint (Python, test only) next to the container, bare
  repositories with synthetic data; new stage "review" in the CI job.

## Impact

- Capability `web-client` (delta). Decision 82, roadmap 13b, manual chapter 16, guideline section 7 (new pages).
- Boards: "Arbeiten · Review im Web" of the design canvas "YAAR Web-Client – UI-Design"; Last run and findings as in the
  manager.
- `Yaar.Core`: `GitRunner.Environment` (empty by default, no change for command line and manager).
