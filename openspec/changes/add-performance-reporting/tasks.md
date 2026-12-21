# Tasks: add-performance-reporting

## 1. Measure
- [ ] 1.1 Record seconds per rule and per run in the usage record; queue time in YAAR Web. Verify: unit tests with a fake clock; old records still read.

## 2. Application layer
- [ ] 2.1 Performance report (periods, per rule, marks) in `ReportingService`. Verify: unit tests on synthetic records under `demo/`, including records without time.
- [ ] 2.2 Server overview across projects with the sum rule of Admin › Costs. Verify: unit tests.
- [ ] 2.3 `yaar report performance` as JSON. Verify: CLI test.

## 3. Clients
- [ ] 3.1 Designs on both canvases first (UI guideline section 7). Verify: boards listed in the guideline.
- [ ] 3.2 Manager page Reporting › Performance. Verify: ViewModel tests, `DesignGuidelineTests`.
- [ ] 3.3 YAAR Web Reporting › Performance (project admins) and Admin › Performance (server admins); reviewers get 403. Verify: end-to-end test in `Web end-to-end (Linux)`.

## 4. Docs
- [ ] 4.1 Manual chapters Reporting and YAAR Web administration with screenshots; decision in `docs/decisions.md`. Verify: `build/check-docs.py`.
