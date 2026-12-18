# Tasks: fix-version-commit

- [x] 1.1 `Directory.Build.targets` appends the commit from `git rev-parse HEAD`. Verify: `SetupCommandTests.Build_from_a_git_checkout_has_the_commit` on CI (asserts a 7-digit commit, on push the pushed commit).
- [x] 1.2 `docs/development.md`. Verify: review in the pull request.
- [ ] 2.1 The owner builds locally and runs `yade --version`. Verify: it shows `0.0.0-dev+<commit>` with the commit of `git log -1`.
