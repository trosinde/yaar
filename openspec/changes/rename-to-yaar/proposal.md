# Proposal: rename-to-yaar

## Why
Other software already uses the name YADE. The owner decided to rename the product to **YAAR – Yet Another AI Reviewer**. The rename must be
complete, and an installed YADE must still be able to update itself.

While checking the update a second problem showed up: Velopack empties `%LOCALAPPDATA%\<package id>` on install and uninstall.
With the package id `Yade` that is the data folder `%LOCALAPPDATA%\yade` (Windows ignores case), so an uninstall deletes
projects and keys although the spec says they stay.

## What Changes
- The name everywhere: solution, projects, namespaces, commands, skills, variables, files, branches, UI, documents, specs and
  the archive. Both names have four letters, so tables and file formats keep their shape.
- An installed YADE updates itself to YAAR. At the first start YAAR takes over the data, the autostart entry and the scheduled
  run; installing the skills removes the old ones.
- Rule repositories and pull requests of YADE keep working (`yade.json`, `yade-stats`, comments, wiki pages).
- Package id `YaarManager`: program folder and data folder are two folders. **BREAKING** for links to the setup, which is now
  `YaarManager-win-Setup.exe`.
- **BREAKING** variables `YADE_*` and the header `X-YADE-Secret` have the new name; YAAR Web starts with a new data volume.

## Capabilities

### New Capabilities
_None._

### Modified Capabilities
- `manager-packaging`: package id, folders, update from YADE.
- `setup`: skills with the former name are removed.

## Impact
- Every file; new `FormerName` (core) and `FormerData` (application layer), both small and the only places with the old name.
- The GitHub repository is renamed to `trosinde/yaar` with the merge. GitHub redirects the old address, also for the update
  check of an installed YADE, as long as nobody creates a new `trosinde/yade`.
- No screen changes except the name.
