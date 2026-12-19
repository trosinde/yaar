# Tasks: fix-jobs-test-timeout

- [x] 1.1 `JobsTests`: the jobs of the ring test wait without a timeout and are released in `finally`. Verify: CI
  "Build and test (Windows)" green on the pull request.
- [ ] 1.2 Release again. Verify: the release workflow of the next tag passes its test step.
- [x] 1.3 Docs: not affected – nothing changes for users of YADE.
