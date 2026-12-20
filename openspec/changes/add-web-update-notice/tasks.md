# Tasks: add-web-update-notice

Work on the branch `change/add-web-update-notice`, so plan and code are one pull request. Start from the newest `main`.

## 1. Check
- [ ] 1.1 Release check and version comparison (design D1, D2). Verify: `UpdateCheckTests` – SemVer order incl. `rc9` <
  `rc13`, drafts skipped, release without web Compose file skipped, prerelease only for prerelease channel, timeout and HTTP
  errors give "could not check".
- [ ] 1.2 Background service once a day, result in `/data/update.json`, off with `YAAR_UPDATE_CHECK=false` (D1, D4). Verify:
  `WebAppTests` with a fake release server; restart keeps the last result.

## 2. Notice
- [ ] 2.1 Commands from one template: download Compose file, down old, backup, up new, and the variant without `ghcr.io`
  (D3). Verify: `UpdateCommandsTests` (real versions, backup after `down` and before `up -d`, never `down -v`).
- [ ] 2.2 Status bar "Update: <version>" and card on Admin › Server with copy buttons, "Checked <time>", "Could not check for
  updates – see the releases", "Update check is off". Verify: end-to-end test with the fake release server as server admin;
  project admin and reviewer see nothing.
- [ ] 2.3 UI guideline: status bar entry and card in section 7 of `docs/design/ui-guideline.md`. Verify: `WebDesignTests`.

## 3. Docs and records
- [ ] 3.1 Manual chapter 16: network line "the container may reach `api.github.com` for the update notice", `YAAR_UPDATE_CHECK`,
  "Update" refers to the card; `.env.example`. Verify: `ManualTests`, docs check in CI.
- [ ] 3.2 Decision row (next free number): notice only, no update from the app, no Docker socket; roadmap row `15a
  add-web-update-notice`. Verify: docs check in CI.
- [ ] 3.3 PR description lists "Visible UI changes". Verify: present in the pull request.

## Workflow follow-up
- Owner check: on his computer with rc13 running, the card offers the next release; commands copied and run once.
- After the merge: `/opsx:archive`.
