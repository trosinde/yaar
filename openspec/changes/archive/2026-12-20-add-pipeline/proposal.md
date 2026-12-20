# Proposal: add-pipeline

## Why
Roadmap 10. Concept section 4: "Pipeline: nur `released`, Kommentare direkt, Build rot bei `critical` und `major`."
Owner request: document how the pull request review in the pipeline fails on major and critical findings. Today
`yaar review run` never fails because of findings.

## What Changes
- `yaar review pipeline <rules> [--repo] [--pr] [--category] [--fail-on major|critical|minor|none] [--no-comments]`:
  runs the released rules, saves the review (usage statistics as usual), posts each finding that is not commented yet
  (same first line, file and line in an existing thread), writes Azure Pipelines issues (`##vso[task.logissue]`, error
  for findings at the gate, warning below) when it runs in a build, and returns exit code 2 when a finding is at or
  above `--fail-on` (default major), 1 on errors or when no released rule could be checked, else 0.
- In a build, `--repo` and `--pr` default to `BUILD_REPOSITORY_URI` and `SYSTEM_PULLREQUEST_PULLREQUESTID`; without
  `YAAR_AZDO_TOKEN` the build identity's `SYSTEM_ACCESSTOKEN` signs in as a bearer token.
- Step template `templates/azure-pipelines/yaar-pr-check.yml`; manual chapter 13 with the working step.

## Capabilities

### New Capabilities
- `pipeline-check`: the pull request check of the pipeline.

### Modified Capabilities
_None._ `yaar review run` keeps its behaviour.

## Impact
- Code: `src/Yaar.Core/Review/AzureDevOps.cs` (bearer, thread location), `src/Yaar.Application/YaarEnvironment.cs`,
  `ReviewService.cs` (`Gate`), `src/Yaar.Cli/ReviewCommand.cs`, `CommandLine.cs` (usage).
- Tests: `ReviewCommandTests` end to end with fake Azure DevOps and fake models.
