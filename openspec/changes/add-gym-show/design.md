# Design: add-gym-show

## D1 One table
`GymReport.ReadTable` returns lines above, columns (`Model`, one column per case name, `Total`, `Gate 1`, `Cost USD`,
`Ø time`), rows and lines below. The CLI prints it with `TextTable`: framed when the output is a console, Markdown
when redirected (agents).

## D2 Cost
`costUsd` of the file; if null and the model settings file has a price for the model id, the sum over the stored
runs of `price.Cost(inputTokens, outputTokens)`, shown with `≈` and explained below the table. Without a price:
`unknown`.

## D3 List
`--list`: one line per result file, newest first: number, date, proposal, percent per model.
