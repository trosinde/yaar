# Tasks: fix-screenshots-merge

- [x] 1.1 `build/merge-screenshots.sh`: merges on green, warns when the checks wait for approval, fails on red. Verify: run with a
  stand-in for `gh` for each outcome.
- [ ] 1.2 Without the secret. Verify: the run after this merge ends green with the warning "Screenshots wait for the owner".
- [ ] 1.3 Owner: create the token and store it as `SCREENSHOTS_TOKEN`. Verify: the next manager change brings a merged
  screenshot pull request.
- [x] 1.4 Docs: not affected – nothing changes for users of YAAR.
