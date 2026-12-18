# Design: rules-table-default

## D1 Options
No option: tables (layout of add-rules-table D1). `--plain`: one line per rule as before. `--active` works with both.
`--table` stays valid so older skill copies keep working until `yade setup` refreshes them.

## D2 Console or agent
`Console.IsOutputRedirected` decides: a person at a console gets padded columns with a dashed line under the header and
titles shortened to 48 characters; redirected output (agents, files) gets the Markdown tables. The skill prints the
Markdown outside a code block so it renders.
