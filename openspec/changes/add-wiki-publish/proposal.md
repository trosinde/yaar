# Proposal: add-wiki-publish

## Why
Owner request: after `yade rules wiki` the pages still had to be committed and pushed by hand, and `wiki.pageUrl` had
to be copied from the browser into `yade.json`. YADE should do both. Publishing the folder as a code wiki in Azure
DevOps ("Publish code as wiki") stays a one-time step for the owner.

## What Changes
- `yade rules wiki <root> --publish [--page-url <url>]`: writes the pages, sets `wiki.pageUrl` in `yade.json` when it
  is missing (given address, else the code wiki that Azure DevOps publishes from the wiki folder of the rule
  repository), commits only the wiki folder and `yade.json`, and pushes the rule branch as a fast-forward.
- When the folder is not published yet, the pages are still pushed and the output says how to publish it once.
- Manager: button "Publish wiki" on the Rules page, as a job.

## Capabilities

### New Capabilities
- `rule-wiki-publish`: commit, push and link template of the rule wiki.

### Modified Capabilities
_None._ `yade rules wiki <root>` without `--publish` keeps its behaviour.

## Impact
- Code: `src/Yade.Core/Review/AzureDevOps.cs` (`CodeWikiAsync`), `src/Yade.Application/RuleDocsService.cs`
  (`PublishWiki`), `src/Yade.Cli/RulesCommand.cs`, `CommandLine.cs`, `src/Yade.Manager.Core/RulesPageViewModel.cs`,
  `src/Yade.Manager/Views/RulesPageView.xaml`.
- Tests: `WikiPublishTests` (local bare repository as push target, fake Azure DevOps).
- Docs: manual 05, skill `yade-wiki`, decision 58.
