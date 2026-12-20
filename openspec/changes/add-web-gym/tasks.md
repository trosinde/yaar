# Tasks: add-web-gym

## 1. Application layer
- [x] 1.1 Rules, measure, results, release, rule folder state, commit and push in `ProjectWorkspace` (D1–D3). Verify: `ProjectWorkspaceTests.Measures_releases_and_pushes_a_rule`.

## 2. Web
- [x] 2.1 Gym jobs in the queue. Verify: end-to-end `GymTests` (job ends "done").
- [x] 2.2 Train › Rules and the gym page of a rule; rights (D4). Verify: end-to-end `GymTests`; `PermissionsTests`.
- [x] 2.3 UI guideline: new page listed. Verify: `WebDesignTests`.

## 3. End-to-end
- [x] 3.1 Stage "gym" in CI. Verify: CI job "Web end-to-end (Linux)" green.
- [ ] 3.2 Owner measures and releases a rule of his project in the browser. Verify: owner confirms.

## 4. Docs
- [x] 4.1 Decision 83, roadmap 13c, manual chapter 16. Verify: `ManualTests`, docs check in CI.
