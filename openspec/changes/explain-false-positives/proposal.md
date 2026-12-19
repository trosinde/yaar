# Proposal: explain-false-positives

## Why

Owner request (19.12.2026): a person who marks a finding as a false positive should write why, and the comment should go to the
rule repository, so the training in the gym can use it. Until now "Wrong" took one of two fixed reasons, kept only on the
reviewer's computer, and the test case stayed in the local rule folder until somebody committed it.

## What Changes

- **"Wrong (false positive) …"** opens a field "Why is this finding wrong?". The comment is needed; Ctrl+Enter saves, Esc cancels.
- **Stored in the rule repository**: one file per decision in `evaluation/feedback/<rule>/` with the place in the pull request, what
  the rule said and the comment. The format is that of `expected-findings.md`.
- **Published by itself** in the background through a pull request that completes on its own, like gym results. Several decisions
  in a row share a pull request. Missed problems take the same way.
- **Used**: the gym measures the cases; the rule detail shows the comments; the skills `yade-improve` and `yade-gym-improve` read them
  for "Do not flag".
- Command line: `yade review false-positive … --reason "<text>"`.

## Impact

- Capabilities `manager-review`, `gym-measure`. Core `ExpectedFindings`, `AddCase`, `GymResults`; application `ReviewService`,
  `PublishService`; manager queue and rule detail. Decision 73. An older YADE does not read the new folder.
