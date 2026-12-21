# Tasks: add-review-results-sync

Owner, 2026-12-21: build it.

## 1. Server
- [x] 1.1 Results key per project (column `ProtectedResultsKey`, `SchemaUpgrade`, `ProjectStore.NewResultsKeyAsync`, audit log). Verify: end-to-end test in `ReviewTests` (key shown once, starts with `yaar_rk_`).
- [x] 1.2 Endpoints list, download, upload with bearer key (`ResultsAccess`, 401/404), 200 MB limit, checks and "youngest wins" of `ReviewTransferService.Open(laterWinsOnSameCommit)`. Verify: `ReviewResultsSyncTests` against a fake server on the same service; end-to-end test (list, download, wrong key 401, no key 401, other project 404).
- [x] 1.3 Card "Results key for managers" with "New results key", shown once, and the certificate fingerprint. Verify: `WebDesignTests`, end-to-end test.

## 2. Application layer and manager
- [x] 2.1 `ReviewResultsSync`: server settings (`results-servers.json`), key in the credential store, list, pull with the import rules, push of own reviews, state of the last sync; certificate accepted when the system trusts it or its fingerprint was confirmed. Verify: `ReviewResultsSyncTests` (both ways, newer commit, same commit, Share now, wrong key, https only, fingerprint).
- [x] 2.2 Setup step 6 and Settings › Shared results with "Test connection", "Trust this certificate", "Save", "Stop sharing". Verify: `SetupAndSettingsTests.Shared_results_need_https_and_a_key`, assistant test through step 6, `DesignGuidelineTests`.
- [x] 2.3 Open pull requests: column "Shared", "Share now", "Sync" as a job with "Last sync"; the automatic sync on opening is the same job; the scheduled run syncs before and after reviewing. Verify: `ReviewResultsSyncTests`, `DesignGuidelineTests`; the page without a server is unchanged (`ReviewPagesTests`).
- [x] 2.4 Settings export "Include keys" for API key and results keys; servers travel always. Verify: `SettingsTransferTests.Yaar_server_travels_and_its_key_only_with_include_keys`, `SettingsTransferViewModelTests`.
- [x] 2.5 `yaar review sync --project <name>`; `yaar settings export --include-keys` (old `--include-api-key` still works). Verify: usage text, service tests.

## 3. Docs
- [x] 3.1 Manual chapters 3, 4, 8, 9, 13, 15 and 16, README, architecture; decision 125; roadmap row 16i. Verify: `build/check-docs.py`.
