# Proposal: rules-table-default

## Why
The owner saw only id, title and severity when asking for the rules and had to piece the overview together. The table
of add-rules-table only appeared with `--table`. The table is the overview; it should come without an option.

## What Changes
- `yaar rules list` prints the tables per category by default.
- In a console the table has aligned columns (Markdown pipes are unreadable there); when the output is redirected,
  as for an agent, it is Markdown, which OpenCode renders as a table.
- `--plain` gives the former one line per rule. `--table` is still accepted and changes nothing.
- Skills, `docs/review.md` and `docs/try-it.md` call `yaar rules list` without `--table`.

## Impact
`src/Yaar.Cli/ProjectsCommand.cs`, `CommandLine.cs`, skills, docs, tests.
