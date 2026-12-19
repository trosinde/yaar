# Tasks: add-wiki-publish

## 1. Implementation
- [x] 1.1 `CodeWikiAsync` on the Azure DevOps host (D1). Verify: `WikiPublishTests` (fake wiki list with another wiki first).
- [x] 1.2 `RuleDocsService.PublishWiki`: pages, link, commit of two paths, push (D1, D2). Verify: `WikiPublishTests` (found, not published, given and invalid address, second run, no work tree).
- [x] 1.3 `yade rules wiki --publish [--page-url]` and usage. Verify: `RulesCommandTests` (usage error, publish output).
- [x] 1.4 Manager button "Publish wiki" with confirmation as a job. Verify: `RulesPageTests` (declined confirmation does nothing); the window by the owner on Windows.

## 2. Docs
- [x] 2.1 Manual 05, skill `yade-wiki`, decision 58, roadmap. Verify: review in the pull request.

## 3. Code scanning
- [x] 3.1 CodeQL notes of pull request #63 fixed instead of only resolved: plain declarations instead of a tuple with a cast in `PublishWiki`, two asserts instead of a tuple with a cast, response helper in the fake wiki handler. Verify: CodeQL check shows no open note for these files; build and tests green.
