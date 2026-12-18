# Proposal: fix-release-status

## Why
The owner released a rule as `released` by mistake. Setting it back to `observe` was refused with "measurement is older
than the rule file; measure again": the release itself had written status and model into the rule file. For the same
reason the documented path `observe` → `released` would always have needed a new measurement.

## What Changes
- A measurement stays current when only the release fields (status, model, level, severity) of the rule changed. New
  result files store a fingerprint of the rule without these fields; older ones skip release and demotion commits.
- `released` → `observe` always works: no measurement, no gates; status (and given level or severity) change, commit
  `Demote <id> to observe`.

## Impact
`GymResults.cs`, `GymReport.cs` (fingerprint in the result file), `GymRelease.cs`, `GymCommand.cs`, `docs/gym.md`,
tests.
