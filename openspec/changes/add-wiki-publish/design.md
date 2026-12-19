# Design: add-wiki-publish

## D1 Where the link comes from
`wiki.pageUrl` already set: kept. `--page-url` given: checked like `yade.json` (absolute http/https, `{id}`) and
written; an invalid value restores the file and fails. Else YADE asks Azure DevOps: repository id of `origin`, then
`GET {project}/_apis/wiki/wikis`; a wiki of type `codeWiki` with that repository id and mapped path `/<wiki folder>`
gives `remoteUrl`, and the template becomes `remoteUrl?pagePath=/{category}/{id}` (pages live at
`<category>/<id>.md`). No such wiki, no Azure DevOps origin or an error: no link, a hint instead.

## D2 What is committed
Only the wiki folder and `yade.json` (`git commit -- <paths>`), so other changes in the rule folder stay uncommitted.
Nothing staged: no commit. The push is the existing fast-forward push of the current branch; a rejected push fails
with git's message.

## D3 Why not publish the wiki itself
Creating a code wiki changes the project's wiki list and needs project rights; it happens once per rule repository.
The owner keeps it manual. YADE finds it afterwards on its own.

## D4 Layers
All logic in `RuleDocsService.PublishWiki` (Application). Command line and manager only pass the root and show the
result (decision 43).
