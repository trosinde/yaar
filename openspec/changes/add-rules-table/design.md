# Design: add-rules-table

## D1 Layout
```
### code

| # | Rule | Title | Status | In review | Severity | Cases bad / good | Last measurement | Next |
|---|---|---|---|---|---|---|---|---|
| 1 | DEMO-001 | Catch blocks do not swallow exceptions | draft | no | major | 1 / 2 | - | measure |

### resources
| 4 | DEMO-003 | ... | observe | yes | major | 2 / 1 | 2026-12-17: bad 2/2, good 1/1, proposal model-a | release when it held up |
```
Numbers run on across categories, so "rule 4" is unique for the whole list.

## D2 Quality
A bad case counts as hit when it was found in at least the required runs (gate 1); a good case counts as clean when no
run reported a finding. Shown for the proposed model; without proposal for the model with the most passed cases,
marked "(best: <model>)".

## D3 Skills
The skills print the table as the command prints it: no own summary, no regrouping. Picking by number maps to the id
in that table.
