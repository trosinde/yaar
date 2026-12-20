# Proposal: add-gym-show

## Why
After a measurement the owner wants to see its result again with one prompt, and in one compact table: today the
agent read the result file and built two tables of its own (boxes, then costs), and costs were missing because the
prices were added after the measurement.

## What Changes
- `yaar gym show <root> <rule-id>`: the last measurement as one table, one row per model: boxes per case, total
  percent, gate 1, cost in USD, mean time; above it rule, date, cases, runs and the file; below total cost and
  proposal. Framed in a console, Markdown for agents. No model call.
- A missing cost is computed from the stored tokens and today's prices and marked `≈`.
- `--list`: every measurement of the rule, newest first.
- New skill `yaar-gym-results` ("show the gym results of API-001").

## Impact
`GymReport.cs`, `GymResults.cs` (`Read` public), `GymCommand.cs`, new `TextTable.cs`, `CommandLine.cs`, skill,
`docs/gym.md`, `docs/try-it.md`, tests.
