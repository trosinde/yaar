# Tasks: change-settings-export-without-key

## 1. File format (`Yaar.Core`)
- [x] 1.1 `SettingsFile` version 2: iterations `0` marks a file without password (key from HKDF over zero bytes, salt and label,
  design D2); `SettingsFileHeader.HasPassword`; version 1 still read; `Write`/`Read` with optional password. Verify:
  `SettingsFileTests.A_file_without_password_opens_without_one`, `A_version_1_file_is_still_read`,
  `A_changed_password_flag_is_found_out`, `Iterations_out_of_range_are_refused_but_zero_means_no_password`.

## 2. Workflow (`Yaar.Application`)
- [x] 2.1 `SettingsExportOptions(IncludeApiKey, Password)` without `NoExpiry`: with key password required and 24 hours, without
  key no password and no expiry (design D1). Verify: `SettingsTransferTests.Without_the_key_there_is_no_password_and_no_expiry`,
  `With_the_key_a_password_is_required_and_the_file_expires_after_24_hours`, `A_password_without_the_key_is_refused`.
- [x] 2.2 Import rules (design D3): no password asked for files without one; a key in a file without password, without expiry or
  with more than 24 hours is refused; version 1 files without key and with expiry still expire and are deleted. Verify:
  `SettingsTransferTests.A_file_without_password_is_imported_without_one`, `A_crafted_key_file_without_password_is_refused`,
  `An_old_file_without_key_still_expires`, the existing expiry and deletion tests adjusted and green.

## 3. Manager
- [x] 3.1 View model: `NoExpiry` and `CanBeBackup` removed; password and generated password cleared when "Include API key" is
  unticked; export possible without password when the key is not included; `AsksPassword` only for `HasPassword` files; notes
  as in design D4. Verify: `SettingsTransferViewModelTests.Password_is_needed_only_with_the_key`,
  `Unticking_the_key_clears_the_passwords`, `A_file_without_password_opens_the_preview_directly`.
- [x] 3.2 `SettingsTransferView.xaml`: "No expiry (backup)" removed, password block visible only with the key, file line "no
  password · no expiry"; setup assistant import works the same. Verify: `SettingsTransferViewModelTests.New_computer_imports_everything_from_the_assistant`,
  `Import_without_the_key_ends_without_model_access`; owner checks both states (5.2).
- [x] 3.3 UI guideline: no new screen; the changed export card follows `docs/design/ui-guideline.md` (board "Settings"). Verify:
  `DesignGuidelineTests`.

## 4. Command line
- [x] 4.1 `yaar settings export <file> [--include-api-key]` asks for a password only with the key; `--no-expiry` accepted with
  the note "--no-expiry is no longer needed: files without the API key never expire."; `import` reads a password only for
  files with one; help text updated. Verify: `SettingsCommandTests.Export_without_the_key_asks_for_no_password`,
  `No_expiry_is_accepted_with_a_note`, `Import_of_a_file_without_password_reads_no_input`.

## 5. Docs and acceptance
- [x] 5.1 New decision (next free number) amending decision 88: password and expiry only with the API key, format version 2,
  no protection without the key; roadmap row 11x; manual chapters 3 (new computer), 11 (API key), 13 and 15
  (commands, files) and README if it mentions the expiry. Verify: `ManualTests`, docs check in CI (`build/check-docs.py`).
- [ ] 5.2 Owner under Windows: export without key → no password asked, "Saved. The file does not expire.", import on a second
  Windows user without password; export with key → password fields appear, import asks for it; a file with key from the day
  before is refused and deleted; an export file of rc8 (version 1) still imports. Verify: owner confirms.
