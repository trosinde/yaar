# Proposal: show-wiki-link-in-findings

## Why

Owner test (19.12.2026, third time): going through the findings he sees no link to the rule's wiki page, although the wiki is up to
date. Two causes. The finding itself never had a link; it stood only in the last line of the comment preview. And that line was
left out without a word when `yaar.json` has no `wiki.pageUrl`: only "Update wiki" looked for the address, and said so only on the
page Rules.

## What Changes

- **Button "Rule DEMO-001 in the wiki" (key W)** in the finding, next to the pull request.
- **YAAR looks for the address itself** while the findings are shown: `yaar.json`, else the code wiki in Azure DevOps, else the
  generated pages in the rule repository (rendered by Azure DevOps). It writes nothing. The comment posted has the same link.
- **Never silent**: without an address the finding says why, and the button opens the rule in the manager.
- **Page names**: Azure DevOps reads a hyphen in a file name as a space, so `DEMO-001.md` is the page "DEMO 001". YAAR asks the wiki
  which form it has and links that; "Update wiki" stores it (`wiki.hyphensAsSpaces`).

## Impact

- Capability `manager-review`. Application `RuleDocsService.FindWiki`, `ReviewWorkflow.Wiki`, core `WikiSettings`. Decision 72.
  Manual chapter 08. `yaar.json` gets the optional key `wiki.hyphensAsSpaces`; older versions ignore it.
