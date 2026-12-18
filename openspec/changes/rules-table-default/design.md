# Design: rules-table-default

## D1 Options
No option: tables (layout of add-rules-table D1). `--plain`: one line per rule as before. `--active` works with both.
`--table` stays valid so older skill copies keep working until `yade setup` refreshes them.

## D2 Console or agent
`Console.IsOutputRedirected` decides: a person at a console gets a framed table (`+---+` lines above and below the header
and at the end, `|` between columns, plain ASCII so every Windows console shows it) with titles shortened to 48
characters; redirected output (agents, files) gets the Markdown tables. The skill prints the
Markdown outside a code block so it renders.
