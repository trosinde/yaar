# Design: add-settings-transfer

## Context

Settings are `projects.json`, `models.json`, `manager.json` and `posting.json` in `%LOCALAPPDATA%\yade`; the key is stored with DPAPI
for one Windows user on one computer, so the files cannot simply be copied. The repository is public.

## Goals / Non-Goals

**Goals**: one file, any computer, unreadable without the password; the import changes nothing unseen.

**Non-goals**: synchronising computers, YADE Web, protection against somebody who has file and password.

## Decisions

### D1: Password, no key pair
With the public key in the file everybody could open it; with a key pair of the target computer it takes two steps and is no
backup. The password has at least 12 characters, is typed twice or generated (20 characters or more), is never stored, logged or
taken as an argument. Wrong password and damaged file give the same message.

### D2: Format
Header in clear: magic, format version, iterations, salt, nonce, time of export, expiry (UTC). Body: JSON of own export records,
AES-256-GCM, header as associated data. PBKDF2-HMAC-SHA256 with 600,000 iterations over a random 16-byte salt, then HKDF-SHA256 with
the info `yade-settings-v1` gives the file key. All from `System.Security.Cryptography`. Checked before any derivation: at most 5 MB,
iterations between 600,000 and 5,000,000, known version.

### D3: The YADE label is no secret
The fixed info separates YADE files from other uses of the password and keeps general tools from opening them directly. It stands in
public code. No build secret: it could be read from the delivered program, and own builds could not exchange files.

### D4: Expiry is a rule of YADE
24 hours; "no expiry" only without the API key, checked when writing and when reading. Checked before the password and again right
before writing. Export time more than 10 minutes in the future: refused, "Check the clock of this computer", not deleted. Who has file
and password can still read it with another program or clock; the manual says so and tells to replace the key in that case.

### D5: Deleting an expired file
Only the chosen file, only with a valid YADE header, past the recycle bin, without asking for the password. The header cannot be
verified without the password; a changed date can therefore only make a copy be deleted early, never make it valid longer. Nothing
is deleted after a wrong password, for a damaged file, an unknown version, an export time in the future or with `--dry-run`.

### D6: Allow list
| File | In the export | Left out |
|---|---|---|
| `projects.json` | name, code repository, branch, rule repository, rule branch | rule folder |
| `models.json` | endpoint, switches, key variable, prices | – |
| `manager.json` | automation, notifications, review filters, reviewer groups | last pages and project, last check, known sign-in, OpenCode |
| `posting.json` | default, rule per author | last posts |
| key store | API key, only when chosen | – |

A test lists every property of the settings records; a new one must be put on one side. URLs with credentials are not exported. The
effective key is exported (variable before store, like `ApiKey.Read`).

### D7: Import
Preview (new, changed, same) from the decrypted records, then all or nothing: copies of the old files in memory, write, restore on error.
Blocked while jobs run. Scheduled run and polling are switched off, values stay. Rule repositories are cloned to the default
folder; without a rule repository the manager asks for the folder, else the project is left out and named. A failed clone keeps the
project for "Refresh".

### D8: A key never goes to a new endpoint unseen
When endpoint or key variable change and the key in use would not be the one of the file – from the key store or an environment
variable – the endpoint is imported switched off. The result says so; "Model source" keeps the new address, and choosing the source
again and saving switches it on. The state in between is "no model access" (change-model-access-optional). So a foreign file cannot
send the key elsewhere. The key of the file is imported only together with its model source.

### D9: Layers
`Yade.Core` knows the container, not the settings. `SettingsTransferService` owns records, preview and import (decision 43).
`manager.json` belongs to the manager; the service reads and merges the travelling properties as JSON by name, so manager and command
line export the same without moving types. A manager test holds every property of the settings against the lists. The manager reads
its settings again as soon as they are written, so it does not write old ones back.

### D10: Values of a file are not trusted
Project names must be valid folder names, code repositories Azure DevOps addresses, rule repositories http, https, ssh or a local
folder; numbers are held to their range and unknown names dropped. Anything else is shown as "not possible".

## Risks / Trade-offs

- A forgotten password cannot be helped. The dialog says so.
- Author names of `posting.json` travel; they are in the encrypted part.
- Deleting reaches no copies in mails, cloud folders or on the old computer.
