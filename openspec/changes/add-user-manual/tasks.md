# Tasks: add-user-manual

- [x] 1.1 Manual `docs/manual/` (index and 11 chapters), `docs/guide.md` removed (D2, D3). Verify: review in the pull request; `ManualTests`.
- [x] 1.2 `README.md`, `docs/README.md`, `docs/development.md` (D1). Verify: `ManualTests.Every_relative_link_points_to_an_existing_file`.
- [x] 1.3 `build/ManualBuilder`, `build/Build-Manual.ps1`, CI step "Build manual (HTML)", release step "Manual (PDF)" (D4). Verify: CI artifact `manual-html`.
- [x] 1.4 `ManualTests` (D5). Verify: `Build and test (Windows)`.
- [ ] 2.1 The owner reads the manual (HTML artifact of the pull request) and sets YADE up on a second computer only with chapter 3. Verify: owner confirms.
- [ ] 2.2 The next release has `Yade-Manual-<version>.pdf` as asset and in the zip. Verify: owner checks the release.
