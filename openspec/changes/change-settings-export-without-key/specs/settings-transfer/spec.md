## MODIFIED Requirements

### Requirement: Encrypted export
YAAR SHALL export its settings into one encrypted file. With the API key the file SHALL be protected by a password of at least
12 characters, typed twice or generated; without the API key YAAR SHALL ask for no password and the file SHALL open in every
YAAR. A password SHALL NOT be stored, logged or accepted as a command line argument. Where the system cannot encrypt, export and
import SHALL NOT be offered.

#### Scenario: Export
- **WHEN** the user exports the settings with the API key and a password
- **THEN** the file shows only format, times and encryption parameters in clear, and "Valid until …" is shown

#### Scenario: Export without the key
- **WHEN** the user exports the settings without ticking "Include API key"
- **THEN** no password is asked for, the file is written and YAAR says "Saved. The file does not expire."

#### Scenario: Password fields follow the key
- **WHEN** "Include API key" is ticked in Settings › Export and import
- **THEN** "Password (at least 12 characters)", "Repeat the password" and "Generate password" appear, and they disappear again when the tick is removed

#### Scenario: Command line without the key
- **WHEN** `yaar settings export <file>` runs without `--include-api-key`
- **THEN** no password is asked for and the file is saved with "no expiry"

#### Scenario: Wrong password
- **WHEN** a file with a password is imported with a wrong password or is damaged
- **THEN** YAAR says "Wrong password or damaged file.", changes nothing and keeps the file

#### Scenario: Import without password
- **WHEN** a file without a password is chosen for the import
- **THEN** YAAR shows the preview without asking for a password

### Requirement: Validity
An export with the API key SHALL be valid for 24 hours. An export without the API key SHALL NOT expire. YAAR SHALL check the
validity before the password and again before writing. A file that holds the API key without a password, without expiry or
valid for more than 24 hours SHALL NOT be imported.

#### Scenario: Expired file
- **WHEN** an expired file is chosen for the import
- **THEN** nothing is imported, the file is deleted and YAAR says "This file expired on … and was deleted. Export the settings again."

#### Scenario: Expired file that cannot be deleted
- **WHEN** the expired file is read-only or in use
- **THEN** nothing is imported and YAAR asks the user to delete it

#### Scenario: Backup
- **WHEN** a file without API key is imported a month later
- **THEN** the import works

#### Scenario: Crafted key file
- **WHEN** a file holds the API key but has no password, no expiry or a validity of more than 24 hours
- **THEN** the import is refused and nothing is written

#### Scenario: Old file with expiry
- **WHEN** a file of the earlier format without API key and with an expiry in the past is chosen
- **THEN** it is treated as expired as before

#### Scenario: Option no longer needed
- **WHEN** `yaar settings export <file> --no-expiry` runs
- **THEN** the export works as without the option and YAAR prints "--no-expiry is no longer needed: files without the API key never expire."

#### Scenario: Key without expiry
- **WHEN** `yaar settings export <file> --include-api-key --no-expiry` runs
- **THEN** the file is valid for 24 hours and YAAR prints "--no-expiry is no longer needed: files without the API key never expire."

#### Scenario: Clock
- **WHEN** the export time is more than 10 minutes in the future
- **THEN** the import is refused with "Check the clock of this computer" and the file is kept
