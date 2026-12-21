# Tasks: add-review-results-sync

**Not to be built until the owner says so.**

## 1. Server
- [ ] 1.1 Results key per project (create, replace, stored protected, audit log). Verify: `ResultsKeyTests` (Web.Tests).
- [ ] 1.2 Endpoints list, download, upload with bearer key, 401/404, size and rate limit, checks of `ReviewTransferService`. Verify: `ReviewResultsApiTests`, end-to-end test (upload, list, download, wrong key).
- [ ] 1.3 Card "Review results" with "New results key", shown once. Verify: `WebDesignTests`, end-to-end test.

## 2. Application layer and manager
- [ ] 2.1 `ReviewResultsClient`: outbox, push, list, pull with the import rules; imported reviews never pushed. Verify: tests against a fake server.
- [ ] 2.2 Project settings "YAAR server" with key in the credential store and "Test connection". Verify: `SetupAndSettingsTests`, `DesignGuidelineTests`.
- [ ] 2.3 Pull on Open pull requests and before the scheduled run; status line. Verify: `ReviewPagesTests`, `AutomationTests`.
- [ ] 2.4a Column "Shared", "Share now" per review and button "Sync" (push and pull as a visible job, "Last sync" next to it) on Open pull requests and Last run; the automatic sync runs as the same job. Verify: `ReviewPagesTests`, `DesignGuidelineTests`.
- [ ] 2.4b Optional setup step "Shared results" with "Skip". Verify: `SetupAndSettingsTests`.
- [ ] 2.4 Settings export "Include keys" for API key and results keys. Verify: `SettingsTransferTests`, `SettingsTransferViewModelTests`.
- [ ] 2.5 `yaar review sync --project <name>`. Verify: `ReviewCommandTests`.

## 3. Docs
- [ ] 3.1 Manual chapters 3, 5, 8, 15 and 16, README; decision 125; roadmap row 16i. Verify: `build/check-docs.py`.
