# Proposal: add-pipeline

## Why
Roadmap 10. Concept section 4: "Pipeline: nur `released`, Kommentare direkt, Build rot bei `critical` und `major`."
Owner request: document how the pull request review in the pipeline fails on major and critical findings. Today
`yade review run` never fails because of findings.

## What Changes
- `yade review pipeline <rules> [--repo] [--pr] [--category] [--fail-on major|critical|minor|none] [--no-comments]`:
  runs the released rules, saves the review (usage statistics as usual), posts each finding that is not commented yet
  (same first line, file and line in an existing thread), writes Azure Pipelines issues (`##vso[task.logissue]`, error
  for findings at the gate, warning below) when it runs in a build, and returns exit code 2 when a finding is at or
  above `--fail-on` (default major), 1 on errors or when no released rule could be checked, else 0.
- In a build, `--repo` and `--pr` default to `BUILD_REPOSITORY_URI` and `SYSTEM_PULLREQUEST_PULLREQUESTID`; without
  `YADE_AZDO_TOKEN` the build identity's `SYSTEM_ACCESSTOKEN` signs in as a bearer token.
- Step template `templates/azure-pipelines/yade-pr-check.yml`; manual chapter 13 with the working step.

## Capabilities

### New Capabilities
- `pipeline-check`: the pull request check of the pipeline.

### Modified Capabilities
_None._ `yade review run` keeps its behaviour.

## Impact
- Code: `src/Yade.Core/Review/AzureDevOps.cs` (bearer, thread location), `src/Yade.Application/YadeEnvironment.cs`,
  `ReviewService.cs` (`Gate`), `src/Yade.Cli/ReviewCommand.cs`, `CommandLine.cs` (usage).
- Tests: `ReviewCommandTests` end to end with fake Azure DevOps and fake models.
