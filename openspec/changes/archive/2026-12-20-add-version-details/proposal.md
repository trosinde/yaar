# Proposal: add-version-details

## Why
`yaar --version` shows `0.0.0-dev` for every local build. The owner cannot tell whether the yaar on the PATH is the new
build or an old copy, which cost a long search today.

## What Changes
`yaar --version` prints the version, the commit the build came from, the time of the running file and its path:
`yaar 0.0.0-dev+7410756 (built 2026-12-18 07:14, C:\Users\me\AppData\Local\Programs\yaar\yaar.exe)`.

## Impact
`src/Yaar.Cli/SetupCommand.cs`, `CommandLine.cs`, `docs/try-it.md`, test. No build change: the .NET SDK already appends
the commit to the informational version in a git checkout.
