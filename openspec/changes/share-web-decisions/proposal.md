# Proposal: share-web-decisions

## Why
Architecture review 20.12.2026, finding 5: decisions on findings made in YAAR Web stayed in its database, those of the managers on the branch
`yaar-stats`. What somebody marked as wrong in the browser was open in the manager, the other way round too, and the precision of a rule
counted only half of the decisions. Decision 85 kept them apart on purpose; the owner changed that.

## What Changes
- YAAR Web puts its decisions on the branch in the format of the manager and reads those of the team.
- It happens in the background: a decision counts on the server at once, and no page waits for the rule repository.
- Decisions made before go to the branch at the first start.

## Impact
- Code: `ProjectWorkspace.SyncDecisions`, `TriageMatch.Merge` (moved out of `ReviewWorkflow`), `DecisionSharing`, `DbTriageStore`, page Findings. Two
  columns, added to older databases at the start.
- User names of YAAR Web stand in the rule repository, as the names of the managers' users do. `triage.shared: false` prevents it.
