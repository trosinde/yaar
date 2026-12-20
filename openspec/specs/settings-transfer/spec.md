# settings-transfer Specification

## Purpose

Export and import of the settings as one encrypted file (decision 88). Introduced by `add-settings-transfer`.

## Requirements

### Requirement: Encrypted export
YAAR SHALL export its settings into one file encrypted with a password of at least 12 characters, typed twice or generated. The
password SHALL NOT be stored, logged or accepted as a command line argument. Where the system cannot encrypt, export and import
SHALL NOT be offered.

#### Scenario: Export
- **WHEN** the user exports the settings with a password
- **THEN** the file shows only format, times and encryption parameters in clear, and "Valid until …" is shown

#### Scenario: Wrong password
- **WHEN** a file is imported with a wrong password or is damaged
- **THEN** YAAR says "Wrong password or damaged file.", changes nothing and keeps the file

### Requirement: What the export contains
The export SHALL contain projects, model source, prices, automation, notifications, review filters, reviewer groups and posting
rules. It SHALL contain the API key only when chosen, off by default. It SHALL NOT contain the GitHub Copilot sign-in, tokens, local
folders, OpenCode settings, reviews, measurements or logs.

#### Scenario: Without the key
- **WHEN** "Include API key" is not ticked
- **THEN** the decrypted content has no API key

#### Scenario: Copilot
- **WHEN** GitHub Copilot is signed in on the exporting computer
- **THEN** the file says only that Copilot is used, and the target asks for a sign-in

### Requirement: Validity
An export SHALL be valid for 24 hours. "No expiry (backup)" SHALL be possible only without the API key. YAAR SHALL check the
validity before the password and again before writing.

#### Scenario: Expired file
- **WHEN** an expired file is chosen for the import
- **THEN** nothing is imported, the file is deleted and YAAR says "This file expired on … and was deleted. Export the settings again."

#### Scenario: Expired file that cannot be deleted
- **WHEN** the expired file is read-only or in use
- **THEN** nothing is imported and YAAR asks the user to delete it

#### Scenario: Backup
- **WHEN** a file without API key and without expiry is imported a month later
- **THEN** the import works

#### Scenario: Key without expiry
- **WHEN** the API key and no expiry are asked for together
- **THEN** the export is refused

#### Scenario: Clock
- **WHEN** the export time is more than 10 minutes in the future
- **THEN** the import is refused with "Check the clock of this computer" and the file is kept

### Requirement: Import with preview
Before writing YAAR SHALL show every entry as new, changed or same. New entries SHALL be chosen, changed ones not. Nothing SHALL be
removed. The import SHALL be written completely or not at all, and SHALL be blocked while a job runs.

#### Scenario: Existing project
- **WHEN** the file has a project of the same name with another branch
- **THEN** it is shown as changed with old and new value and is written only when the user ticks it

#### Scenario: Error while writing
- **WHEN** writing one of the files fails
- **THEN** all settings are as before the import

#### Scenario: Automation and posting
- **WHEN** the file has a scheduled run and "Allow" for an author
- **THEN** the scheduled run arrives switched off with its times, and the author gets "Ask"

#### Scenario: Delete after import
- **WHEN** a file with the API key was imported completely and "Delete the file after import" is ticked, as by default
- **THEN** the file is deleted

### Requirement: Crafted files
YAAR SHALL hold every value of a file to what the settings allow and SHALL show an entry it cannot accept as not possible.

#### Scenario: Project name with a path
- **WHEN** the file has a project named `../evil` or a rule repository `ext::…`
- **THEN** the entry cannot be chosen and nothing is written or cloned for it

### Requirement: Key and endpoint belong together
YAAR SHALL NOT use a stored API key or one from the environment for an imported endpoint before the user confirmed it. When an
environment variable goes before the imported key, YAAR SHALL say so.

#### Scenario: Other endpoint without a key
- **WHEN** the import changes the endpoint and brings no API key
- **THEN** the endpoint is switched off until the user confirms the stored key or enters a new one, and no request goes to it before

#### Scenario: No key store
- **WHEN** a file with an API key is imported on a system without a key store
- **THEN** all other entries can be imported and the key is shown as not possible with the reason
