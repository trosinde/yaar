# Proposal: add-gym-progress

## Why
In OpenCode the owner saw only "1 Shell" and a spinner while a measurement ran in the background, with no idea how far
it was. He also wants to train several rules at once, limited to two or three at the same time.

## What Changes
- `gym measure` prints a start line (models × cases × runs = calls) and one line per model call with model, case, run,
  hit or miss, duration and estimated time left; fetching a pull request case is announced.
- Each measurement writes a status file; `yaar gym status [<root>]` shows all running and recent measurements in one
  table (progress, start, time left, state, proposal).
- At most 3 measurements run at once on one computer (`--max-measurements`), the same rule never twice; refused before
  any model call.
- Skill `yaar-gym`: measure in the foreground; several rules only on request, in the background, with `gym status`.

## Impact
`GymMeasure.cs` (progress callbacks), new `GymRuns.cs`, `GymCommand.cs`, `CommandLine.cs`, skill, `docs/gym.md`, tests.
