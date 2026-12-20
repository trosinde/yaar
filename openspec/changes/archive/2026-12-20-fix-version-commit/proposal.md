# Proposal: fix-version-commit

## Why
The owner's local build prints `yaar 0.0.0-dev (built ...)` without the commit. Change `add-version-details` relied on
the .NET SDK appending the commit to the informational version; the SDK does that only when its Source Link git reader
works, and on the owner's computer it silently did not. Without the commit the owner cannot tell which build runs.

## What Changes
- The build takes the commit from `git rev-parse HEAD` itself (`Directory.Build.targets`) and appends it to the
  informational version: `0.0.0-dev+<commit>` locally, `<tag>+<commit>` in a release. The SDK's own append is off, so
  the commit appears exactly once.
- A checkout owned by another user still gets the commit (`safe.directory` for this one command).
- Without git or outside a checkout the build still succeeds, the version just has no commit.

## Impact
`Directory.Build.targets` (new), `docs/development.md`, test. No code change in `yaar --version`.
