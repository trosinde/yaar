# Tasks: add-settings-transfer

## 1. File format
- [x] 1.1 Container with header, derivation and encryption (D1–D3). Verify: `SettingsFileTests.Round_trip`, `Same_password_gives_different_files`, `Without_the_label_the_file_does_not_open`.
- [x] 1.2 Limits and damage. Verify: `SettingsFileTests.One_changed_byte_is_found`, `Other_cut_and_newer_files_are_refused_before_the_password`, `Iterations_out_of_range_are_refused`.
- [x] 1.3 Expiry with a given time (D4). Verify: `SettingsFileTests.Valid_until_24_hours`, `A_later_expiry_written_into_the_header_does_not_help`, `Export_time_in_the_future_is_refused`; `SettingsTransferTests.The_key_needs_an_expiry_and_must_exist`.

## 2. Service
- [x] 2.1 Travelling parts of `manager.json` by name (D9). Verify: `SettingsTransferViewModelTests.Every_property_is_listed`, `Imported_automation_stays_off_and_is_not_written_back`.
- [x] 2.2 Export records and allow list (D6). Verify: `SettingsTransferTests.Only_what_may_travel_is_in_the_file`, `Addresses_with_credentials_stay_behind`.
- [x] 2.3 Preview and import, all or nothing (D7). Verify: `SettingsTransferTests.A_new_computer_gets_everything_with_the_key`, `Changed_entries_are_not_chosen_and_nothing_is_removed`, `Automation_arrives_off_and_allow_becomes_ask`, `Error_while_writing_restores_the_old_files`.
- [x] 2.4 New endpoint without its key (D8). Verify: `SettingsTransferTests.Stored_key_is_not_sent_to_an_imported_endpoint`, `A_key_of_the_environment_is_not_sent_either`, `The_key_comes_only_with_its_model_source`.
- [x] 2.5 Delete expired file and after import (D5). Verify: `SettingsTransferTests.Expired_file_is_deleted_without_the_password`, `A_file_that_expires_in_the_preview_is_not_imported`, `Wrong_password_wrong_clock_and_foreign_files_delete_nothing`, `Read_only_expired_file_gives_a_message`.
- [x] 2.6 Crafted files (D10). Verify: `SettingsTransferTests.Projects_of_a_crafted_file_are_blocked`, `Values_of_a_crafted_file_are_held_to_their_range`.

## 3. Manager
- [x] 3.1 Section "Export and import", not offered without `AesGcm.IsSupported`. Verify: `SettingsTransferViewModelTests.Key_and_backup_exclude_each_other_and_passwords_are_checked`, `Import_without_the_key_ends_without_model_access`.
- [x] 3.2 "Import settings from a file…" on the first assistant step. Verify: `SettingsTransferViewModelTests.New_computer_imports_everything_from_the_assistant`.
- [x] 3.3 UI guideline, new screen in section 7. Verify: `DesignGuidelineTests`.

## 4. Command line
- [x] 4.1 `yaar settings export` and `import`. Verify: `SettingsCommandTests`, without a key store as on Linux.

## 5. Docs and acceptance
- [x] 5.1 Decision 88, roadmap 11k, manual with the limits of expiry and deletion. Verify: `ManualTests`, docs check in CI.
- [ ] 5.2 Owner: export with key, import for a second Windows user; export without key; file of the day before; wrong password. Verify: owner confirms.
