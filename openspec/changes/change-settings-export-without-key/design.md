# Design: change-settings-export-without-key

## Context
`add-settings-transfer` (decision 88) writes every export encrypted with a password and valid for 24 hours; "No expiry (backup)"
is a check box that works only without the API key. The owner wants the expiry only with the API key, and the password only
then too. Today's code: `SettingsFile` (container, version 1), `SettingsTransferService.Export` with
`SettingsExportOptions(Password, IncludeApiKey, NoExpiry)`, `SettingsTransferViewModel` with `NoExpiry` and `CanBeBackup`, view
`SettingsTransferView.xaml`, `SettingsCommand` with `--include-api-key | --no-expiry`.

## Goals / Non-Goals
**Goals:** the key decides everything – with key: password and 24 hours; without key: neither. One file format for both. Old
files keep working.

**Non-Goals:** an optional password without the key (keeps the screen simple; whoever wants a protected backup takes the key
along or protects the folder). Changes to preview, posting, automation or key store rules. YAAR Web.

## Decisions

### D1 The key decides, there is no second choice
`SettingsExportOptions(string? Password = null, bool IncludeApiKey = false)`: `NoExpiry` goes away. With `IncludeApiKey` the password is
required and checked as today (`MinPasswordLength`), the expiry is `now + Validity`. Without it a password is refused
(`ArgumentException`, so no client can write a password-protected file without key by mistake) and the expiry is `null`.
Alternative "optional password without key" was left out (Non-Goals).

### D2 Format version 2 with a password flag
Header stays the same length; version becomes 2 and the iteration field doubles as the flag:
- iterations `0`: no password. The file key is HKDF-SHA256 over a key of 32 zero bytes with the random salt and the label
  `yaar-settings-v1`. Same AES-256-GCM, header as associated data. This is integrity and keeps the content out of plain
  text, it is **no protection**; code comments and manual say so.
- iterations 600 000 to 5 000 000: password, as today.
Reading accepts version 1 (always with password, iterations in range) and version 2. Writing always writes version 2.
`SettingsFileHeader` gets `HasPassword`. `SettingsFile.Read(file, password?)`: a password for a file without one, or none for a
file with one, is a usage error of the caller, not a user message.

Why keep the encryption without a password: one reader for both kinds, the header (dates, flag) stays authenticated, and the
file is no readable JSON in mails or chat. Plain JSON was considered and dropped for these reasons.

### D3 Import rules
- `Check` returns the header; the client asks for a password only when `HasPassword`.
- After decrypting: content with an API key requires `HasPassword`, an expiry and at most 24 hours (extends today's check in
  `Open`). Otherwise `NotAllowed` with "This file holds an API key without the protection YAAR requires; YAAR does not import it."
- Expiry check and deletion of expired files unchanged; they apply to every file that has an expiry, so version 1 files
  without key and with expiry still expire.
- "Delete the file after import": default stays ticked with the key, unticked without.

### D4 Manager screen (Night Ops, no new tokens)
Export card, top to bottom:
1. "Include API key" with the note below:
   - not ticked: "The file holds no API key, needs no password and does not expire. Everyone with YAAR can read it: projects,
     repository addresses, model source and prices."
   - ticked: "Everyone with this file and the password can read the API key. The file expires after 24 hours."
   - no key stored: "No API key stored." (as today)
2. Password block ("Password (at least 12 characters)", "Generate password", "Repeat the password", generated password with
   "Copy") inside one panel bound to `IncludeKey` via the existing `Visible` converter. Removing the tick clears both
   password boxes and the generated password, so nothing stays in memory unseen.
3. "Export settings…": enabled without key always, with key only when the passwords match the rules (as today).
The check box "No expiry (backup)" and its note are removed; `NoExpiry`, `CanBeBackup` leave the view model.
Import card: the password panel is bound to `AsksPassword`, which becomes true only for a file with `HasPassword`; for a file
without password, choosing the file opens the preview directly. The file line shows "no password · no expiry" for such files.
Setup assistant, "Import settings from a file…": same behaviour (it uses the same view model).

### D5 Command line
`yaar settings export <file> [--include-api-key]`: password prompt (hidden or standard input) only with the key. `--no-expiry`
stays accepted for scripts, does nothing and prints "--no-expiry is no longer needed: files without the API key never
expire." Together with `--include-api-key` it no longer fails; the file then gets 24 hours. `yaar settings import` reads the
password only for `HasPassword` files; for others standard input is not read. Help text and manual chapter 15 updated.

## Risks / Trade-offs
- A file without the key reveals project names, repository addresses, endpoint and prices to whoever gets it → manual and the
  note on the screen say so; addresses with embedded credentials are still not exported (unchanged rule).
- A crafted file could claim "no password" and carry a key → D3 refuses it after decrypting; test for it.
- Older YAAR (version 1 reader) cannot read version 2 files → "This file needs a newer YAAR", as designed for newer formats.

## Migration Plan
No data migration. Release notes: files without key no longer expire and need no password; old files still import.
