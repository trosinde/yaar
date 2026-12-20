## ADDED Requirements

### Requirement: Wiki page of the rule in a finding
A finding SHALL have a button that opens the wiki page of its rule. The manager SHALL find the address from `yaar.json`, else from the
code wiki of the rule repository, else from the generated pages in that repository, without writing anything. The comment preview
and the posted comment SHALL have the same link. Without an address the finding SHALL say why.

#### Scenario: No address in yaar.json
- **WHEN** the wiki is published in Azure DevOps and `yaar.json` has no `wiki.pageUrl`
- **THEN** the button opens the wiki page and the comment links it

#### Scenario: No wiki
- **WHEN** neither a code wiki nor generated pages are found
- **THEN** the finding says why, and the button opens the rule in the manager

#### Scenario: Hyphen in the file name
- **WHEN** the wiki has the page of `DEMO-001.md` as "DEMO 001"
- **THEN** the link leads to "DEMO 001"
