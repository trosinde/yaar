# Proposal: add-release

## Why

The owner wants to test the whole chain in one go without building from source: download a release, run one setup,
then work in OpenCode or Copilot CLI with the skills already there (decision 26). Later the tray manager takes this
over, as for the MCP servers.

## What Changes

- Release workflow: a tag `v<x>.<y>.<z>[-pre]` builds `yade.exe` (Windows x64, self-contained, one file), signs it
  with the repository's signing certificate (prereleases may be unsigned), packs it with the skills, the English docs
  and the synthetic `demo` into `yade-<version>-win-x64.zip`, adds SBOM and checksums, and publishes a GitHub release.
- The skills ship next to `yade.exe`.
- `yade setup`: copies the skills to `~/.agents/skills` (read by both OpenCode and Copilot CLI), writes the model
  settings with the endpoint URL when none exist, asks for the first project, offers to add the folder to the user's
  PATH. Every step can be skipped; existing settings are kept.
- `yade --version`.

## Impact

- New capability `release`. No new package. `docs/try-it.md` starts from the release.
