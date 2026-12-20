# Design: add-version-details

## D1 Sources
- Version: informational version before `+` (release builds pass the tag, local builds are `0.0.0-dev`).
- Commit: the part after `+`, first 7 characters; left out when the build had no git information.
- Built: last write time of `Environment.ProcessPath` in local time, works for local builds and the release exe; the
  build stays deterministic because nothing is compiled in.
- Path: `Environment.ProcessPath`, shows which copy on the PATH runs.
