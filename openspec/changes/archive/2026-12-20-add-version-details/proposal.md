# Proposal: add-version-details

## Why
`yade --version` shows `0.0.0-dev` for every local build. The owner cannot tell whether the yade on the PATH is the new
build or an old copy, which cost a long search today.

## What Changes
`yade --version` prints the version, the commit the build came from, the time of the running file and its path:
`yade 0.0.0-dev+7410756 (built 2026-12-18 07:14, C:\Users\me\AppData\Local\Programs\yade\yade.exe)`.

## Impact
`src/Yade.Cli/SetupCommand.cs`, `CommandLine.cs`, `docs/try-it.md`, test. No build change: the .NET SDK already appends
the commit to the informational version in a git checkout.
