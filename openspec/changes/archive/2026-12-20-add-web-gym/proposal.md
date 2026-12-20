# Proposal: add-web-gym

## Why

Phase 3 of YADE Web (concept `docs/konzept/yade-web-client.md`, decision 81): project admins train the rules of their
project in the browser – measure a rule in the gym, read the result, release it – like in the manager, without
"Improve in OpenCode", which stays in the manager. Nothing reaches the rule repository without an admin's click.

## What Changes

- **Application layer**: `ProjectWorkspace` gets the gym workflows of a project: rules with their next step, measure a
  rule (gym models of `yade.json`), stored results, release as observe or released (commit in the local rule folder),
  state of the rule folder, commit and push. Git commits as "YADE Web"; the message names the person.
- **Jobs**: the queue also runs gym measurements, one at a time with reviews.
- **Pages**: Train › Rules (next step, Measure, Results, Update rules, Commit and push with the state of the rule folder)
  and the gym page of a rule (result table, Measure, Release as observe / released). Only admins of the project change
  anything; reviewers have no Train.
- **End-to-end**: stage "gym": measure DEMO-001 against the fake model, release it as observe, push to the test rule
  repository; the reviewer has no access.

## Impact

- Capability `web-client` (delta). Decision 83, roadmap 13c, manual chapter 16, guideline section 7.
- Boards: Train · rules and Train · gym as in the manager's design.
