# rule-wiki-publish Specification

## Purpose

Publishing the rule wiki: commit and push of the wiki folder and the link template from the code wiki (decision 58). Introduced by `add-wiki-publish`.

## Requirements

### Requirement: Publish the rule wiki
`yaar rules wiki <root> --publish` SHALL write the wiki pages, commit only the wiki folder and `yaar.json` when they changed, and push the current branch of the rule repository as a fast-forward. A root that is no git work tree or no branch SHALL fail without a commit.

#### Scenario: Pages are pushed
- **WHEN** the owner runs `yaar rules wiki <root> --publish` in a rule repository with new pages
- **THEN** one commit with the wiki folder is pushed to the rule branch

#### Scenario: Nothing changed
- **WHEN** the command runs again without changes
- **THEN** no commit is made and the output says nothing was to commit

### Requirement: Link template
When `yaar.json` has no `wiki.pageUrl`, `--publish` SHALL set it: from `--page-url` (checked like `yaar.json`), else from the Azure DevOps code wiki of the origin repository whose mapped path is the wiki folder, as its address plus `?pagePath=/{category}/{id}`. An existing value SHALL be kept.

#### Scenario: Code wiki found
- **WHEN** the wiki folder is published as a code wiki
- **THEN** `wiki.pageUrl` is written and committed with the pages

#### Scenario: Invalid address
- **WHEN** `--page-url` lacks `{id}`
- **THEN** the command fails and `yaar.json` stays unchanged

### Requirement: Hint before the wiki is published
When no code wiki is found, the pages SHALL still be pushed and the result SHALL say how to publish the folder once (Publish code as wiki, repository, branch, folder) or to give `--page-url`.

#### Scenario: Not published yet
- **WHEN** Azure DevOps lists no code wiki for the folder
- **THEN** the pages are pushed, `wiki.pageUrl` stays empty and the hint names the folder
