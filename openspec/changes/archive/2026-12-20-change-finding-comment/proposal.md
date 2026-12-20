# Proposal: change-finding-comment

## Why
A review comment should say at once how serious and how demanding the finding is, describe it briefly and link the
rule's wiki page (decision 46).

## What Changes
- The prompt asks for messages of one or two sentences.
- Each finding stores the rule's wiki address (`RuleUrl`, from `wiki.pageUrl`) when the review runs, so `review apply`
  and the pipeline need no rule folder.
- Comment: `**[severity | level] id title**`, short description, fix, `[Rule <id> in the wiki](<url>) · _YAAR · rules
  at <commit>_`. Without `pageUrl` the comment stays as before.
- Docs: decision 46, manual chapter 8.

## Impact
Saved reviews from before have no link; their comments stay as before.
