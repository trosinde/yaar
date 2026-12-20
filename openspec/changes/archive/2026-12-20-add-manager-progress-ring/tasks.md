# Tasks: add-manager-progress-ring

## 1. Application layer
- [x] 1.1 `ReviewStep` with fraction and text; `ReviewWorkflow.Run` and `AutomationService.Run` report it (D2). Verify: `ReviewWorkflowTests`, `AutomationServiceTests`.

## 2. Manager
- [x] 2.1 `JobReporter`, job fraction, registry fraction and summary (D1). Verify: `JobsTests`.
- [x] 2.2 Amounts from review, automation, measurement and update; bars on "Run review" and the gym card. Verify: `ReviewPagesTests`, `JobsTests`.
- [ ] 2.3 WPF ring control, header with fade and click, bars in the jobs list and pages (D3). Verify: CI build; manual check on Windows.
  CI build green; the look of the ring and the fade on Windows is open for the owner.

## 3. Docs
- [x] 3.1 Decision 55, manual. Verify: review in the pull request.
