# Proposal: rules-table-default

## Why
The owner saw only id, title and severity when asking for the rules and had to piece the overview together. The table
of add-rules-table only appeared with `--table`. The table is the overview; it should come without an option.

## What Changes
- `yade rules list` prints the tables per category by default.
- `--plain` gives the former one line per rule. `--table` is still accepted and changes nothing.
- Skills, `docs/review.md` and `docs/try-it.md` call `yade rules list` without `--table`.

## Impact
`src/Yade.Cli/ProjectsCommand.cs`, `CommandLine.cs`, skills, docs, tests.
