# Proposal: change-settings-export-without-key

## Why
Owner request, 21.12.2026: an export of the settings always has an expiry, and the owner wants one only when the API key
travels. Without the key the file is a backup or a way to set up a colleague's computer, and an expiry of 24 hours only gets in
the way. The password is asked for only when "Include API key" is ticked: without the key it protects nothing the owner
considers secret, and asking for it makes the common case harder.

## What Changes
- **Without the API key:** no password and no expiry. The file is written in the same format, but it can be opened by every
  YAAR. Import asks for no password.
- **With the API key:** unchanged – password of at least 12 characters (typed twice or generated), valid for 24 hours, an
  expired file is deleted on an import attempt, "Delete the file after import" ticked by default.
- **Manager, Settings › Export and import:** the check box "No expiry (backup)" goes away. The password fields and "Generate
  password" appear only while "Include API key" is ticked; the notes below say what the file holds and how long it is valid.
- **Import:** the password field appears only for a file that has a password.
- **Command line:** `yaar settings export <file> [--include-api-key]` asks for a password only with `--include-api-key`.
  `--no-expiry` is still accepted for scripts, changes nothing and prints a note. `yaar settings import` asks for a password
  only when the file has one.
- **File format version 2** marks whether the file has a password. Files of version 1 (all with a password, with or without
  expiry) are still read as before.
- **BREAKING (small):** a file without the API key no longer protects projects, repository addresses, endpoint and prices by a
  password. The manual says so.

## Capabilities

### New Capabilities
- none

### Modified Capabilities
- `settings-transfer`: password and expiry only with the API key; import without password for such files; format version 2.

## Impact
- Code: `SettingsFile` (`Yaar.Core`), `SettingsTransferService` (`Yaar.Application`), `SettingsTransferViewModel`
  (`Yaar.Manager.Core`), `SettingsTransferView` and the import step of the setup assistant (`Yaar.Manager`), `SettingsCommand`
  and help text (`Yaar.Cli`).
- Screen: Settings › Export and import changes (board "Settings" of the design canvas, `docs/design/ui-guideline.md`,
  decision 65); no new screen, no new tokens.
- Docs: decision 88 amended by a new decision, roadmap, manual chapters 3 (new computer), 11 (API key), 13/15 (commands, files).
- Existing exports keep working; a version 1 file without key still expires when its header says so (the header is
  authenticated and cannot be changed).
