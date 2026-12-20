# Tasks: change-docs-automation

## 1. Screenshots
- [x] 1.1 `screenshots.yml`: push to `main` with the same paths; job "Bring the screenshots to main" (commit to `bot/screenshots`, open or update the pull request, dispatch CI, wait for the required checks, squash-merge; update and retry up to three times). Verify: after this pull request is merged, the workflow on `main` opens and merges the screenshot pull request (the workflow file itself is in its paths).
- [x] 1.2 `ManualTests.Every_screenshot_is_shown_somewhere`. Verify: build and tests green.

## 2. Docs follow the change
- [x] 2.1 `build/check-docs.py` and the step "Docs follow the change" in "OpenSpec validate" (pull requests only). Verify: run locally on a commit that changes `src/Yaar.Cli` only (fails, names the file) and with `Docs: not affected` in a task list (passes); green on this pull request.
- [x] 2.2 `CLAUDE.md`, pull request template, `docs/development.md`, `docs/manual/images/README.md`. Verify: review.

## 3. Owner
- [ ] 3.1 The first run on `main` stopped with "GitHub Actions is not permitted to create or approve pull requests"; the pictures came by hand (#72). The owner allowed it: change-actions-create-prs, applied with `/setup-repository`. Verify: the next merge of a manager change brings a merged screenshot pull request.
