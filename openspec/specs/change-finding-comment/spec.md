# change-finding-comment Specification

## Purpose

How a finding reads as a comment in the pull request: severity, level, description, fix and the wiki link of the rule (decision 46). Introduced by `change-finding-comment`.

## Requirements

### Requirement: Comment with severity, level, description and wiki link
A posted finding SHALL start with severity and level, followed by the rule id and title, a short description, the fix
and, when `wiki.pageUrl` is set, a link to the rule's wiki page.

#### Scenario: With wiki address
- **WHEN** a finding of DEMO-001 is posted and `wiki.pageUrl` is set
- **THEN** the comment starts with `**[major | L2] DEMO-001 No silent catch**` and ends with
  `[Rule DEMO-001 in the wiki](<address>) · _YADE · rules at <commit>_`

#### Scenario: Without wiki address
- **WHEN** `wiki.pageUrl` is not set
- **THEN** the comment ends with `_YADE · rule DEMO-001 at <commit>_` as before
