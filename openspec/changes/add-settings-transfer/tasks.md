# Tasks: add-settings-transfer

## 1. File format
- [ ] 1.1 Container with header, derivation and encryption (D1–D3). Verify: `SettingsFileTests.Round_trip`, `Same_password_gives_different_files`, `Without_the_label_the_file_does_not_open`.
- [ ] 1.2 Limits and damage. Verify: `SettingsFileTests` for wrong password, one changed byte in header and body, cut file, too large, iterations out of range, newer version.
- [ ] 1.3 Expiry with `TimeProvider` (D4). Verify: `SettingsFileTests.Valid_until_24_hours`, `Export_time_in_the_future_is_refused`, `Key_without_expiry_is_refused_on_write_and_read`.

## 2. Service
- [ ] 2.1 Move the travelling parts of `ManagerSettings` (D9). Verify: existing manager tests unchanged, architecture test.
- [ ] 2.2 Export records and allow list (D6). Verify: `SettingsTransferTests.Every_property_is_listed`, `Key_only_when_chosen`, `Tokens_never_travel`, `Url_with_credentials_is_refused`.
- [ ] 2.3 Preview and import, all or nothing (D7). Verify: `SettingsTransferTests.New_is_chosen_changed_is_not`, `Automation_arrives_off`, `Allow_becomes_ask`, `Error_while_writing_restores_the_old_files`, `Running_job_blocks_the_import`.
- [ ] 2.4 New endpoint without key (D8). Verify: `SettingsTransferTests.Stored_key_is_not_sent_to_an_imported_endpoint` with a recording handler.
- [ ] 2.5 Delete expired file and after import (D5). Verify: `SettingsTransferTests.Expired_file_is_deleted`, `Wrong_password_deletes_nothing`, `Foreign_file_is_not_deleted`, `Read_only_file_gives_a_message`, `Delete_after_import_only_on_success`.

## 3. Manager
- [ ] 3.1 Section "Export and import" with dialogs, hidden without `AesGcm.IsSupported`. Verify: `SettingsTransferViewModelTests`.
- [ ] 3.2 "Import settings from a file…" in the first assistant step; afterwards only missing steps are open. Verify: `SetupAndSettingsTests.Import_fills_the_assistant`.
- [ ] 3.3 UI guideline, new screens in section 7. Verify: `DesignGuidelineTests`.

## 4. Command line
- [ ] 4.1 `yade settings export <file> [--include-api-key | --no-expiry]` and `import <file> [--dry-run] [--overwrite] [--delete-after]`, password hidden or from standard input. Verify: `SettingsCommandTests`, also on Linux without key store.

## 5. Docs and acceptance
- [ ] 5.1 Decision 88, roadmap 11k, manual with the limits of expiry and deletion. Verify: `ManualTests`, docs check in CI.
- [ ] 5.2 Owner: export with key, import for a second Windows user; export without key; file of the day before; wrong password. Verify: owner confirms.
