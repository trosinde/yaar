# Tasks: add-comment-analysis

## 1. Application layer
- [ ] 1.1 `CommentAnalysisService`: estimate, packages of 50 through `ModelGateway` with forced JSON, grouping, `candidates.json` without names. Verify: tests with a fake model and the synthetic comments of `demo/`.
- [ ] 1.2 Create drafts, add as cases, skip (`evaluation/discovery.md`, skipped titles dropped later). Verify: tests on a temporary rule folder.
- [ ] 1.3 Architecture test stays green (logic only in `Yaar.Application`). Verify: `ArchitectureTests`.

## 2. Command line
- [ ] 2.1 `yaar rules discover analyze | create | skip`, estimate and question, `--yes`. Verify: CLI tests.
- [ ] 2.2 Skill `yaar-rule-discovery` calls `analyze` instead of reading the comments itself. Verify: skill text check in the skills test.

## 3. Manager
- [ ] 3.1 Train › New rules: "Find candidates · ≈ N USD" next to "Find candidates in OpenCode", candidates table, "Create N drafts and measure", "Add N as cases", "Skip", folded single comments. Verify: `TrainPagesTests`, `DesignGuidelineTests`.

## 4. YAAR Web
- [ ] 4.1 Page Train › New rules for admins of the project: people and period, estimate card, job, candidates table, same actions. Verify: `WebDesignTests`, `PermissionsTests`, end-to-end test on the fake services.

## 5. Docs and design
- [ ] 5.1 Manual chapters on new rules (manager and web), README line, decision in `docs/decisions.md`, roadmap 16b. Verify: `build/check-docs.py`.
- [ ] 5.2 UI guideline: move the planned screens of this change into section 7. Verify: `DesignGuidelineTests`, `WebDesignTests`.
