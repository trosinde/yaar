# projects Specification

## Purpose

Projects of YADE: code repository, target branch, rule repository and gym models, set up step by step. Introduced by `add-guided-project-setup`.

## Requirements

### Requirement: Guided project setup
`yade projects add` without options SHALL ask for name, code repository, target branch, rule repository or folder,
rule branch and gym models, check every answer before the next question, show a summary and save only after
confirmation.

#### Scenario: Complete dialogue
- **WHEN** the user answers all questions with valid values and confirms the summary
- **THEN** the project is saved with repository, branch, rule folder, rule repository and rule branch

#### Scenario: Wrong branch
- **WHEN** the user enters a target branch that does not exist
- **THEN** the dialogue says `branch '<name>' not found` with the existing branches and asks again

#### Scenario: Cancel
- **WHEN** the user gives an empty answer to a question without default
- **THEN** nothing is saved and the command ends with exit code 1

#### Scenario: Rule repository by URL
- **WHEN** a rule repository URL and branch are given and the working folder is empty
- **THEN** the repository is cloned there on that branch and the rules are validated

### Requirement: Edit and show
`yade projects edit <name>` SHALL run the dialogue with the stored values as defaults; `yade projects show <name>`
SHALL print the stored values.

#### Scenario: Edit keeps values
- **WHEN** every question of `yade projects edit orders` is answered with Enter
- **THEN** the stored project is unchanged

### Requirement: Branches in use
Commands with `--project` SHALL use only pull requests into the target branch and SHALL stop when the rule folder is
not on the rule branch.

#### Scenario: Rule folder on another branch
- **WHEN** the rule folder is on `develop` and the project expects `main`
- **THEN** the command stops with `rule folder is on 'develop', project expects 'main': git checkout main`

#### Scenario: Pull requests of the target branch
- **WHEN** `yade review prs --project orders` runs and the target branch is `main`
- **THEN** only pull requests into `main` are listed

### Requirement: Without dialogue
`yade projects add` with all values as options SHALL check them and save without asking.

#### Scenario: Script
- **WHEN** name, repository, rule folder or rule repository, and optionally branch and rule branch are given as options
- **THEN** the project is saved without a question

### Requirement: Default model in setup and dialogue
`yade setup` and the project dialogue SHALL show the current default model and SHALL let the user keep it with Enter or
change it by number.

#### Scenario: Set default is shown
- **WHEN** a project's `yade.json` has `defaultModel: model-a` and `yade setup` runs with answer `2`
- **THEN** setup shows `model-a` as current and marked, and `yade.json` then has `defaultModel: model-b`

#### Scenario: Missing default
- **WHEN** rules have no model and `yade.json` has no `defaultModel`
- **THEN** setup says that none of the rules can be loaded and asks for the default model
