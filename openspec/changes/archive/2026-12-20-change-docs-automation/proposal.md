# Proposal: change-docs-automation

## Why
The owner plans many changes in parallel and does not want to ask each time for README, manual and screenshots to be
brought up to date. Today the screenshots are rendered on pull requests but only reach the branch by hand, and nothing
stops a pull request that changes the manager or the command line without touching the manual.

## What Changes
- **Screenshots after every merge**: the workflow "Screenshots" also runs on pushes to `main` that change the manager,
  `tools/Screenshots` or `demo/`. When a picture changed it commits them to `bot/screenshots`, opens or updates that
  pull request, starts CI on it (a dispatch, because the workflow token starts no workflows) and squash-merges it when
  the required checks are green; if `main` moved on, it updates the branch and checks again (three attempts). Pull
  requests still only render (artifact), so parallel pull requests never conflict on pictures.
- **Docs follow the change**: the required check "OpenSpec validate" gets the step `build/check-docs.py`. A pull
  request that changes `src/Yaar.Manager*`, `src/Yaar.Cli`, `skills/` or `templates/` must change `README.md` or
  `docs/manual/*.md`, or its OpenSpec change says `Docs: not affected – <reason>`.
- `ManualTests`: every picture in `docs/manual/images` and `docs/assets` is shown by a chapter or the README.
- `CLAUDE.md`, pull request template, `docs/development.md` and `docs/manual/images/README.md` describe it.

## Impact
`.github/workflows/screenshots.yml`, `.github/workflows/ci.yml`, `build/check-docs.py`, `tests/Yaar.Cli.Tests`,
docs. Needs the repository setting "Allow GitHub Actions to create and approve pull requests"; without it the job stops
with that message. No product code changes.
