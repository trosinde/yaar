# Tasks: add-manager-progress-ring

## 1. Application layer
- [ ] 1.1 `ReviewStep` with fraction and text; `ReviewWorkflow.Run` and `AutomationService.Run` report it (D2). Verify: `ReviewWorkflowTests`, `AutomationServiceTests`.

## 2. Manager
- [ ] 2.1 `JobReporter`, job fraction, registry fraction and summary (D1). Verify: `JobsTests`.
- [ ] 2.2 Amounts from review, automation, measurement and update; bars on "Run review" and the gym card. Verify: `ReviewPagesTests`, `JobsTests`.
- [ ] 2.3 WPF ring control, header with fade and click, bars in the jobs list and pages (D3). Verify: CI build; manual check on Windows.

## 3. Docs
- [ ] 3.1 Decision 55, manual. Verify: review in the pull request.
