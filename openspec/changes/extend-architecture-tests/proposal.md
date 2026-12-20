# Proposal: extend-architecture-tests

## Why
Architecture review 20.12.2026: the architecture tests stop a client from building infrastructure (`new RepoCache`), but not from calling the
core directly. Four places read rules and settings past the application layer. Nothing is wrong there today; it is
how the double implementation of the decisions began.

## What Changes
- The four places go through the application layer.
- Two new checks in every pull request: clients read rules, settings, reviews and the cache only through the application layer, and they
  write only the files on a list that names a reason for each.

## Impact
- Code: `ProjectService.Validate`, `ProjectService.Categories`, `RuleDocsService.Page`; command line and manager call them. No
  behaviour changes.
