# Design: add-shared-triage

- **D1 Same branch as the statistics, own clone.** `yade-stats` already holds team data without code, is written only through new
  files and retries a push on top of the new state; a decision is the same kind of data. The decisions use their own clone
  below the statistics folder (`stats/triage/repos/…`), so a decision and the daily statistics collection never share a work
  tree. One lock per process around a push.
- **D2 One file per decision, never changed.** Appending to one file per pull request would let two pushes of the same moment
  conflict. A new file per decision cannot conflict; a changed decision is a new file, the newest counts, the old one stays as
  history.
- **D3 Local first.** The local file stays the outbox and the cache: the decision is written there with `shared: false`, the push
  sets `shared: true`. Nothing waits for the network before the next finding; a failed push loses nothing. Old entries
  without id get one when they are pushed.
- **D4 Matching with play.** Reviews are not shared (code and finding text stay off the rule repository, decisions 30 and
  37), so every person reviews the pull request again. The same problem may come with another line. A record matches findings
  of the same source commit, rule and file within `lineTolerance` lines; it is given to the nearest one, so two findings close
  together are not both decided by one record. A record of another commit decides nothing (as before).
- **D5 Posted from Azure DevOps.** A comment counts as YADE's when it carries YADE's mark (`ReviewComments.IsYade`), stands
  at the finding's file and line (± tolerance) and its first line names the rule id. It is read when findings are listed and
  just before posting, so two people never post the same finding twice. The pull request list does not read comments (one call
  per pull request would be too slow); it counts only records.
- **D6 Who.** `GET {collection}/_apis/connectionData` gives the signed-in identity (token or Windows sign-in); its display name
  and id go with the record. Without an answer the Windows user name is taken. Names are shown, never ranked.
- **D7 Fetch once a minute.** Reading the shared decisions is one `git fetch` of one branch; the workflow keeps them for 60
  seconds, so To do, the pull request list and the findings page read the branch once.
- **D8 Switch.** `triage.shared: false` keeps decisions on the computer as before, for teams that do not want names in the
  rule repository.
- **D9 Changing a decision** (owner, 20.12.2026): "Change decision" (C) on a decided finding. Someone else's decision:
  confirmation and a reason. Leaving "posted": the YADE thread is answered "Withdrawn: <reason>" and closed
  (`CloseThreadAsync`: comment, then `PATCH status=closed`), never deleted, so the history stays in the pull request; a
  closed YADE thread no longer counts as posted. Leaving "wrong": the record keeps the path of its test case
  (`case`), the file is deleted in the rule folder and `RulePublisher` publishes the deletion with the next feedback. The
  newest decision counts, also for precision.
- **D10 YADE Web** (owner: "after the principle of the web app"): decisions stay one row per finding in its database, so a
  change replaces the row and the audit log keeps the old decision; no confirmation dialog (pages work without script),
  "Change decision" is a fold-out under the decision with the reason field; the test case is deleted in the project's
  rule clone and leaves with the next "Commit and push". Comment and test case are taken back with the same helpers as
  the manager (`TriageMatch.CommentThreads`, `WithdrawnReply`, `TakeBackCase`).
- **Not part of this change:** sharing between manager and YADE Web (two stores), the command line (it records no
  decisions).
