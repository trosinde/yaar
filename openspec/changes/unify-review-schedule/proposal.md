# Proposal: unify-review-schedule

## Why
Architecture review 20.12.2026, smaller findings: whether a pull request was reviewed at its current commit was answered in seven places, in
the manager, the application layer and YAAR Web. The saved reviews of a repository were listed in two, and the manager and YAAR Web
each worked out for themselves when automatic work is due. One change of the rule would have to find them all.

## What Changes
- `ReviewSchedule` answers "is this review current?" and "is it due?" for every client.
- `ReviewStore.Latest` lists the saved reviews of a repository for both callers.
- An architecture test fails when another place compares the commits itself.

## What stays different
The manager's automatic run has a budget and posts by Allow, Ask and Block; YAAR Web puts jobs into its queue and posts nothing. These are
decisions of the owner (18, 81), not doubled logic.

## Impact
- Code: `Yaar.Application`, `ReviewStore`, `AutomationController`, `ReviewScheduler`, `ReviewBoard`. No behaviour changes.
