# Tasks: add-rule-improve

## 1. Application layer
- [x] 1.1 `RuleImproveService`: estimate, diagnosis in one call, proposal as diff and case, kept locally. Verify: `RuleImproveServiceTests` with a fake model.
- [x] 1.2 Accept (restore on a broken rule), reject, step 3 only, three rounds. Verify: `RuleImproveServiceTests`.
- [x] 1.3 Workspace methods for YAAR Web. Verify: end-to-end test.

## 2. Command line
- [x] 2.1 `yaar rules improve … [--case-only] [--yes] | --show | --accept | --reject`. Verify: `RuleImproveCommandTests`.

## 3. Manager
- [x] 3.1 Rule detail: "Improve · ≈ N USD", proposal panel, "Accept and measure again", "Reject · go to step 3", "Reject"; gym ending "Improve". Verify: `TrainPagesTests`, `DesignGuidelineTests`.

## 4. YAAR Web
- [x] 4.1 Results page of a rule: "Improve" with estimate card, job, proposal, accept with the measurement's estimate card. Verify: end-to-end stage `discovery`.

## 5. Docs and design
- [x] 5.1 Manual chapters 7, 13, 16, README, decision, roadmap 16c. Verify: `build/check-docs.py`.
- [x] 5.2 UI guideline: the planned screens of this change become built ones. Verify: `DesignGuidelineTests`, `WebDesignTests`.
