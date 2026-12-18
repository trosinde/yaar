# Design: add-review-batch-skill

Visual design (variants A and B): https://claude.ai/artifact/SVnneM9tF5DUC4hnBfsPdL

**Open: the owner picks A or B as the default.** A = full matrix as below. B = compact (proposal): status line
("3 PRs with findings · 1 clean · 1 no rule applies · 1 error"), a traffic-light column with the most severe finding
per pull request, only pull requests with findings as rows, only rules with a hit as columns, `new` marks for findings
and pull requests that were not in the last overview; clean pull requests, pull requests no rule applies to, errors and
rules without a hit collapse into one line each below the table. `--all` prints A.

## Result matrix (`yade review overview`)

One row per pull request, one column per rule, one symbol per cell. Example: project demo, category `code`, status
observe + released, four open pull requests.

Review overview · demo · category code · observe + released · 4 pull requests · 3 rules · 0.012 USD · 2026-12-18 15:10

| PR | Title | Author | DEMO-001 | DEMO-003 ᵒ | DEMO-004 | Findings | USD |
|---|---|---|:-:|:-:|:-:|---|--:|
| #42 | Add order worker | D. Author | ✓ | 🔴 1 | 🟡 2 | 🔴 1 · 🟡 2 | 0.006 |
| #43 | Update logging | S. Weber | 🟡 1 | ✓ | – | 🟡 1 | 0.004 |
| #41 | Fix login timeout | M. Keller | ✓ | – | ✓ | – | 0.002 |
| #44 | Refactor parser | A. Muster | × | × | × | error: merge base not found | 0.000 |
| **Hits** | | | **1 / 3** | **1 / 2** | **1 / 2** | **4 findings in 2 of 4 PRs** | **0.012** |

`✓` checked, nothing found · `–` no file of the pull request applies to the rule (no model call) · `🔴` critical,
`🟡` major, `⚪` minor with the number of findings (the most severe symbol when a cell has several severities) · `×` not
run (error) · `ᵒ` rule in `observe`: its findings are posted only with explicit approval.

Rows: most severe first (critical, then major, then minor, then clean, then errors), then by pull request id.
Columns: by rule id. Last row per rule: pull requests with a finding / pull requests where the rule applied – a rule
that never hits is visible at once (decision 37). The `Findings` column of a failed pull request carries the error line
shortened to the cell.

## Details only on request

The matrix is the result. The skill shows nothing more unless the user asks:

- "show #42" → `yade review show --project demo --pr 42` (every finding of that pull request with code)
- "show #42 DEMO-003" → `yade review show --project demo --pr 42 --finding <n>` for the findings of that rule
- "go through #42" → `yade-review` from step 5 (post / wrong / skip, finding by finding)

## Width

Many rules make the table wide; the category filter is the first filter for that reason. With more than 8 rule columns
`overview` prints the matrix in blocks of 8 rule columns, each block with the PR column repeated.
