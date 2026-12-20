# Proposal: fix-web-rule-publish

## Why
Architecture review 20.12.2026, finding 2: the rule folder of a project in YAAR Web can get stuck for good. A release is a local
commit until an admin clicks "Commit and push". When the rule branch moves meanwhile – every gym result and release of a
manager moves it –
- "Update rules" refuses (fast-forward only),
- "Commit and push" is refused by the server (not a fast-forward),
- every review fails, because it updates the rules first,
and no page offers a way out. Where the rule branch takes changes only through pull requests (the owner's rule), "Commit and
push" never worked at all. The manager has neither problem: it publishes through a pull request that completes by itself.

## What Changes
- **Update keeps the server's own work on top**: releases and test cases that wait are put on the newest state of the branch.
- **"Commit and push" publishes as the manager does**: through `PublishService`, a pull request that completes by itself, never past
  a policy. One that waits is named with its policies and not opened twice. A rule repository outside Azure DevOps gets a push.
- **A conflict has a way out**: when both sides changed the same place nothing changes, the page names the files and offers "Take
  the rule branch"; what the server had stays in a local branch.
- **Reviews go on** during a conflict with the rules the server has, and say so in the result.
- One git change at a time per rule folder: pages and jobs no longer meet in it.

## Impact
- Code: `RuleRepository` (`SyncKeepingLocal`, `TakeBranch`), `ProjectWorkspace`, page Train. Manager and command line keep
  their way of syncing: they never touch a person's commits.
- Changes decision 83 in one point: git's refusal of a protected branch is no longer the end.
