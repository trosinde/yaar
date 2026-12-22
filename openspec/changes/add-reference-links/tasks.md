# Tasks: add-reference-links

- [ ] 1.1 Stage 1 of the check first, red: list of names, both clients, list of exceptions in the guideline (D7, D8). Verify: the test lists the places
      of design.md; a synthetic view with a plain `RuleId` fails, one with `RuleLink` passes, an unused exception fails.
- [ ] 1.2 `RuleLink` and `PullRequestLink` in the manager with target, tooltip, ↗, missing rule (D1, D3, D5). Verify: `ReferenceLinkTests` –
      pull request with findings, clean one, one without a review; rule there and gone.
- [ ] 1.3 Manager pages of the table in design.md, `GridTable` with links in cells and headers (D4). Verify: stage 1 green for the manager;
      `ReviewPagesTests`: PR cell opens the findings, header opens the rule, a cell with findings still opens the side panel.
- [ ] 1.4 Components and pages of YAAR Web, with rights (D6). Verify: stage 1 green for the web; `PermissionsTests`: a reviewer gets no link into Train.
- [ ] 1.5 Stage 2: `tools/Screenshots --check-links` as a step of `Build and test (Windows)`; the same check in the end-to-end tests of
      YAAR Web (D7). Verify: a branch with one plain id on "Last run" turns the build red with page and text; the step stays below 2 minutes.
- [ ] 1.6 Docs: `docs/design/ui-guideline.md` sections 6 and 8, `docs/manual/04-the-window.md`, `08-review.md`, `10-reports.md`, `16-web-client.md`, roadmap
      row to done. Verify: `build/check-docs.py`, `ManualTests`.
- [ ] 1.7 Owner check on Windows: Last run → pull request → Back; Last run → rule → Back; Costs → rule → Back; look of the headers on "Last run".
      Verify: owner.
