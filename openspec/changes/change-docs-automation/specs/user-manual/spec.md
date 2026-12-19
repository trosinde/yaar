## ADDED Requirements

### Requirement: Docs follow every user-visible change
A pull request that changes the manager, the command line, the skills or the pipeline template SHALL change
`README.md` or a chapter of `docs/manual/`, unless its OpenSpec change states `Docs: not affected` with a reason. The
required check "OpenSpec validate" SHALL fail otherwise.

#### Scenario: Manager page changed without docs
- **WHEN** a pull request changes `src/Yade.Manager.Core/` and neither `README.md` nor `docs/manual/*.md`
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
