# Design: rename-to-yaar

## Context
Checked in the source of Velopack 1.2.161: the update check takes the highest version of the feed and does not compare the
package id; applying a package with another id replaces the folder `current`, removes the old uninstall entry, writes the new
one, updates the shortcuts and starts the main program named in the new package. The installation folder stays where it is.

## Decisions

### D1 One update instead of a second installer
The next release is offered to an installed YADE like every other. No bridge version is needed.
*Alternative:* keep the package id `Yade` for ever – the old name would stay in Windows Settings and the data problem too.

### D2 Package id `YaarManager`
It must differ from the data folder `yaar`. A YADE that updates keeps the program folder `%LOCALAPPDATA%\Yade`; its data moves
to `%LOCALAPPDATA%\yaar`, so an uninstall no longer reaches it.

### D3 Data is moved at start, not in the installer hook
Velopack ends a hook after 15 seconds. `FormerData.Adopt` runs before anything opens the data folder, in the manager and the
command line; a move on the same drive takes no time. Each entry is moved once and only when there is none of that name, so a
locked folder is moved at the next start. Cloned rule folders get their new path in `projects.json`. The cache stays: its work
trees hold absolute paths, and it is downloaded again.

### D4 Keys
A stored key is protected with a name of the product. It is decrypted with the old one, protected with the new one, and the old
file is deleted. A key that cannot be read stays and is reported in the log. The name of the key variable in `models.json` does
not change, because the user may have set it.

### D5 Rule repositories
`yade.json` is used until it is renamed, because colleagues may still have YADE. `yaar-stats` starts from `yade-stats`, so
reports keep their history.

## Risks
- A YADE in the team writes to `yade-stats` after `yaar-stats` exists → its records are missing in reports; the manual says so.
- The update itself can only be tested on Windows with a real release → owner check 4.1.
