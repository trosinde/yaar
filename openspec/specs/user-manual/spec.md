# user-manual Specification

## Purpose

The user manual in `docs/manual/`: chapters for users, pictures rendered by a workflow, kept up to date by every change. Introduced by `add-user-manual`.

## Requirements

### Requirement: User manual
The repository SHALL contain a user manual under `docs/manual/` with an index that links every chapter, written for
users without experience: installation and setup step by step, daily use, and troubleshooting with cause and fix.

#### Scenario: Index complete
- **WHEN** a chapter `NN-name.md` exists in `docs/manual/`
- **THEN** `index.md` links it

#### Scenario: Links resolve
- **WHEN** the manual, `README.md`, `docs/README.md` or `docs/development.md` link a relative path
- **THEN** the file or folder exists

#### Scenario: Commands exist
- **WHEN** the manual names a command `yaar <command> <sub-command>`
- **THEN** the usage of the command line has it

### Requirement: Manual as PDF
The manual SHALL be built as one HTML in CI for every pull request, and a release SHALL attach it as
`Yaar-Manual-<version>.pdf` and include it in the zip.

#### Scenario: Pull request
- **WHEN** CI runs on a pull request
- **THEN** the artifact `manual-html` holds the manual as HTML

#### Scenario: Release
- **WHEN** a version tag is released
- **THEN** the release assets and the zip contain `Yaar-Manual-<version>.pdf`

### Requirement: Manager first
The README and the user manual SHALL describe the YAAR Manager first: every task a user does in the manager is
explained with the manager's pages and buttons. The command line and the skills of the AI assistant SHALL stay
documented in a chapter of their own and in the reference.

#### Scenario: A task with a page in the manager
- **WHEN** a chapter explains a task that the manager has a page for (for example measuring a rule)
- **THEN** it explains the page first and names the command only as an alternative

#### Scenario: Internals
- **WHEN** a text explains how YAAR works inside (layers, files, how a review is made)
- **THEN** it is in `docs/architecture.md` or another technical document, not in the manual

### Requirement: Screenshots of the real views
The pictures of the manager in the README and the manual SHALL be rendered from the real WPF views by
`tools/Screenshots` with synthetic data only, and the workflow `screenshots.yml` SHALL render them on a Windows runner
for pull requests that change the manager.

#### Scenario: Pull request changes the manager
- **WHEN** a pull request changes `src/Yaar.Manager*`, `tools/Screenshots` or `demo`
- **THEN** the workflow uploads the pictures as artifact `screenshots`

#### Scenario: Committed by hand
- **WHEN** the owner starts the workflow by hand with "commit" on a branch other than `main`
- **THEN** changed pictures are committed to that branch

#### Scenario: Release
- **WHEN** a version is released
- **THEN** the manual PDF contains the pictures

### Requirement: Docs follow every user-visible change
A pull request that changes the manager, the command line, the skills or the pipeline template SHALL change
`README.md` or a chapter of `docs/manual/`, unless its OpenSpec change states `Docs: not affected` with a reason. The
required check "OpenSpec validate" SHALL fail otherwise.

#### Scenario: Manager page changed without docs
- **WHEN** a pull request changes `src/Yaar.Manager.Core/` and neither `README.md` nor `docs/manual/*.md`
- **THEN** the step "Docs follow the change" fails and names the changed files

#### Scenario: Internal refactoring
- **WHEN** the tasks of the pull request's OpenSpec change contain `Docs: not affected – <reason>`
- **THEN** the step passes

### Requirement: Screenshots follow every merge
After a merge into `main` that changes the manager, `tools/Screenshots` or `demo/`, the workflow "Screenshots" SHALL
render the pictures again and bring changed pictures to `main` through a pull request from `bot/screenshots` that it
merges itself once the required checks are green. On pull requests it SHALL only render them.

#### Scenario: Merge that changes a page
- **WHEN** a pull request that changes a page of the manager is merged
- **THEN** the pictures on `main` show the new page after the screenshot pull request is merged, without anyone asking

#### Scenario: Nothing changed
- **WHEN** the rendered pictures equal those on `main`
- **THEN** no pull request is opened

#### Scenario: Every picture is used
- **WHEN** the tests run
- **THEN** every picture in `docs/manual/images` and `docs/assets` is shown by a chapter or the README

### Requirement: Screenshots wait openly for an approval
When GitHub holds the checks of the screenshot pull request, the workflow "Screenshots" SHALL end with a warning that names the pull request and the next step. It SHALL NOT approve its own checks or bypass the branch protection.

#### Scenario: Owner's token is stored
- **WHEN** the secret `SCREENSHOTS_TOKEN` exists and changed pictures were rendered on `main`
- **THEN** the checks of the pull request start by themselves and the workflow merges it when they are green

#### Scenario: No token
- **WHEN** the secret is missing
- **THEN** the job is green with the warning "Screenshots wait for the owner", and the pull request stays open
