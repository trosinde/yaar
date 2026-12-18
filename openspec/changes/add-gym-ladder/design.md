# Design: add-gym-ladder

## D1 Order
`CheapestFirst`: input plus output price per million tokens, models without price last, then by id. The view keeps
the order the models were asked for.

## D2 When a model can no longer pass
After each case: a bad case with fewer hits than gate 1 needs (4 of 5), or a good case with a finding in any run.
Granularity is the case (its runs run in parallel). The remaining cases of that model are not run; `note` says why.

## D3 Ladder stop
After a model completed all cases and passes gate 1 and gate 2, every later model gets `note: not measured: cheaper
model <id> passed` and no runs.

## D4 Compatibility
`MeasureAsync` keeps its behaviour unless `ladder` or `stopEarly` is set; the CLI sets both unless `--all`.
