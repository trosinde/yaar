# Proposal: add-shared-triage

## Why

Owner request of 20.12.2026: the manager goes to several people. Whoever goes through the findings of a pull request shall see
what others already decided – posted, wrong, skipped – with the reason, who and when. Today every decision stays in a file on
the computer of the person who made it (`reviews/<repo>-pr<N>-triage.json`); two people go through the same findings twice and
may post the same comment twice. The decisions also feed "ready for released" (rule effectiveness), which today counts only
the decisions on one computer.

YAAR Web gets the same in its database (concept `docs/konzept/yaar-web-client.md`). Manager and command line share through
the rule repository, like the usage statistics.

## What Changes

- Every decision becomes a record on the branch `yaar-stats` of the rule repository, folder `triage/`, one file per decision
  (`triage/<repository key>/pr<N>/<time>-<id>.json`): repository, pull request, source commit, rule, file, line, decision,
  reason, who (Azure DevOps display name and id), when, YAAR version. No code, no finding text.
- The decision is written on the computer first and pushed right after it. A push that fails keeps it on the computer as
  "not shared"; the next reading of the pull requests or findings pushes it again. Decisions made before this change are
  pushed the same way, with the current user as the person.
- Reading pull requests and findings fetches the shared decisions (at most once a minute) and merges them with the local
  ones; the newest decision on a finding counts. Without the rule repository (offline, no `origin`) the local ones count.
- Decisions find their finding with some play: same source commit, rule and file, line at most `triage.lineTolerance`
  (default 3) lines away, the nearest finding wins. Two people's reviews of the same commit may put a finding one or two lines
  apart.
- A YAAR comment that is already on the pull request at the finding's file and line (± tolerance) with the rule's id counts
  as posted, also without a record (comments from before this change and from the pipeline). Post never posts a second time.
- Findings page: the list shows every finding of the pull requests, decided ones with the decision and, when someone else
  decided, the name ("wrong · Demo Reviewer"); the queue starts at the first open finding and moves over decided ones. The
  chosen decided finding says who decided what and when ("Marked wrong by Demo Reviewer on 2026-12-21 14:02: …"). Different
  decisions of two people are marked "⚠ different decisions". Decisions not shared yet are named below the buttons.
- A decided finding can get a new decision ("Change decision", key C): someone else's needs a confirmation and a reason;
  leaving "posted" answers the YAAR comment "Withdrawn: <reason>" and closes its thread, leaving "wrong" takes its test
  case back (deleted and published with the next review feedback).
- YAAR Web gets the same "Change decision" under a decided finding, after its own principle: the row in its database is
  replaced, the audit log keeps the old decision.
- `yaar.json` gets `triage.shared` (default true) and `triage.lineTolerance` (default 3); Settings › Project › rule
  repository settings edits both.
- Reports say "decisions of the team" when shared.

## Impact

- New capability `shared-triage`. Core: `StatsBranch` stores and reads any folder of the branch, `AzureDevOpsHost.CurrentUserAsync`,
  `TriageSettings` in `YaarConfig`. Application: `TriageRecord`, `TriageMatch`, `TriageSharing`, `ReviewWorkflow`
  (`Findings`, `Queue`, `Decide`, `Decisions`, `SharingProblem`), `ReviewService.CurrentUser`, `RuleConfigFile`.
  Manager: findings page (list column "State", note above the buttons), rule repository settings, reports text.
- Screens: no new screen; the findings page follows the board "PRDetail" of the design canvas (decision 65) with a wider
  column State and one more line of text in the card.
- Command line: unchanged; it does not record decisions today.
- YAAR Web: unchanged in this change; its decisions stay in its database (pull request #101).
- People's names in the rule repository: new. Only for showing who decided; reports keep grouping by path and team, never by
  person.
