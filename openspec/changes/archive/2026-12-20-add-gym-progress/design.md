# Design: add-gym-progress

## D1 Progress
`GymMeasure.MeasureAsync` takes `progress` (after every call) and `preparing` (before a case's input is built). The CLI
prints under a lock and flushes each line, so an agent shell shows it live. Time left = elapsed / done × remaining.

## D2 Status files
One JSON file per rule folder and rule (`<rule>-<8 hex of the folder path>.json`) in `%LOCALAPPDATA%\yaar\gym-runs`
(`YAAR_GYM_RUNS`, `--runs-dir`): rule, folder, process id, start, last update, done, total, state, proposal. Written
atomically (temp file + move) after every call and at the end (finished or failed). A running file whose process is
gone shows as stopped. Files older than a day and not running are removed when listed.

## D3 Limit
Before any model call: refused when the same rule of the same folder is active, or when `--max-measurements`
(default 3) are active. Parallel calls inside one measurement stay `--parallel` (default 4), so at most 12 calls run at
once with the default limit.
