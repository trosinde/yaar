# Tasks: rename-to-yaar

## 1. Name
- [x] 1.1 Every text and path from YADE to YAAR. Verify: `git grep -i yade` finds only `FormerName`, the places that use it, their tests, the manual section "You have YADE installed", decision 94, `SECURITY.md` and this change; CI build and all tests.

## 2. Coming from YADE
- [x] 2.1 `FormerData`: data folder, project paths, keys (D3, D4). Verify: `FormerDataTests`.
- [x] 2.2 `yade.json`, `yade-stats`, comments and wiki pages (D5). Verify: `FormerDataTests`, `UsageStatsTests.Records_on_the_branch_of_yade_are_read_and_continued`.
- [x] 2.3 Skills with the former name are removed. Verify: `SetupCommandTests.Renamed_skill_is_removed`.
- [x] 2.4 Autostart entry and scheduled run are taken over. Verify: CI build; 4.1.

## 3. Release and docs
- [x] 3.1 Package id `YaarManager` in `release.yml` (D2). Verify: the next release has all mandatory assets.
- [x] 3.2 Manual chapter 3, README, decision 94, roadmap, `SECURITY.md`. Verify: `build/check-docs.py`, review.

## 4. Owner
- [ ] 4.1 The owner updates an installed YADE from the next release. Verify: projects, key, reviews, autostart and scheduled run are there; `yaar --version` works in a new terminal.
- [ ] 4.2 The owner uninstalls YAAR on a test computer. Verify: `%LOCALAPPDATA%\yaar` is still there.
