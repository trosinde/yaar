# Proposal: fix-incomplete-pull-requests

## Why
On a real Azure DevOps Server, `yaar projects edit` rejected a repository URL that worked before with
"Azure DevOps answered an unexpected pull request". The access check lists the open pull requests, and one of them
lacked a field that YAAR required (for example `lastMergeTargetCommit` while the merge is not computed or has a
conflict, or `repository.remoteUrl`). One odd pull request blocks the whole project setup.

## What Changes
- Pull request parsing requires only id, source and target branch. Missing merge commits stay empty; a missing
  clone URL falls back to the repository URL of the project.
- The error names the pull request and the missing field.
- The access check in the project dialogue accepts the repository when branches can be read; a failing pull request
  list is printed as a note, not as a rejection.
- `yaar review run` stops with a plain reason when a pull request has no merge commits yet.

## Impact
`src/Yaar.Core/Review/AzureDevOps.cs`, `src/Yaar.Core/Review/Reviewer.cs`, `src/Yaar.Cli/ProjectDialog.cs`, tests.
