# Proposal: polish-finding-queue

## Why
The design of the finding queue (board "Review · triage") lists the rules of the review with what each did – a finding, nothing,
no matching file. Without it a silent rule cannot be told from one that did not run. Gap D2 of the reconciliation of plan and
software (owner, 20.12.2026); "Open in Azure DevOps", the other half of D2, is already there (key O).

## What Changes
- Finding queue: line "Rules in this review: DEMO-001 1 finding · DEMO-004 nothing found · DEMO-003 no matching file" for the
  pull request of the current finding, findings first; nothing for reviews saved before the rules were recorded.
- Roadmap 11s, no new decision.

## Capabilities

### New Capabilities
- `manager-review`: rules of the review in the finding queue.

### Modified Capabilities
None.

## Impact
`ReviewWorkflow.RulesInReview`, `FindingQueueViewModel`, finding queue view (board "Review · triage": one line of subtle text),
manual chapter 8.
