# Proposal: add-wiki-publish

## Why
Owner request: after `yaar rules wiki` the pages still had to be committed and pushed by hand, and `wiki.pageUrl` had
to be copied from the browser into `yaar.json`. YAAR should do both. Publishing the folder as a code wiki in Azure
DevOps ("Publish code as wiki") stays a one-time step for the owner.

## What Changes
- `yaar rules wiki <root> --publish [--page-url <url>]`: writes the pages, sets `wiki.pageUrl` in `yaar.json` when it
  is missing (given address, else the code wiki that Azure DevOps publishes from the wiki folder of the rule
  repository), commits only the wiki folder and `yaar.json`, and pushes the rule branch as a fast-forward.
- When the folder is not published yet, the pages are still pushed and the output says how to publish it once.
- Manager: button "Publish wiki" on the Rules page, as a job.

## Capabilities

### New Capabilities
- `rule-wiki-publish`: commit, push and link template of the rule wiki.

### Modified Capabilities
_None._ `yaar rules wiki <root>` without `--publish` keeps its behaviour.

## Impact
- Code: `src/Yaar.Core/Review/AzureDevOps.cs` (`CodeWikiAsync`), `src/Yaar.Application/RuleDocsService.cs`
  (`PublishWiki`), `src/Yaar.Cli/RulesCommand.cs`, `CommandLine.cs`, `src/Yaar.Manager.Core/RulesPageViewModel.cs`,
  `src/Yaar.Manager/Views/RulesPageView.xaml`.
- Tests: `WikiPublishTests` (local bare repository as push target, fake Azure DevOps).
- Docs: manual 05, skill `yaar-wiki`, decision 58.
