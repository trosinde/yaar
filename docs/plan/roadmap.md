# YADE – Roadmap of OpenSpec changes

Source: `docs/konzept/yade-konzept.md`. One change at a time: `/opsx:propose` → owner approves → `/opsx:apply`
→ pull request → `/opsx:archive`. The next change starts after the previous one is merged.
Changes are proposed from this list when their turn comes.

Order change (owner, 2026-12-17): the spike (2) needs the real endpoint and key, which this cloud session does not
have; it is deferred and run by the owner locally. `add-repo-cache` (4) comes next, it depends only on 0.

| # | Change | Scope | Depends on | Done when |
|---|---|---|---|---|
| 0 | `setup-repository` | Repository hardening like the owner's MCP servers, .NET skeleton | – | merged, `/setup-repository` audit all `OK` |
| 1 | `add-rule-format` | Rule format (Markdown file per rule, front matter), schema, loader, `yade rules validate` | 0 | demo rules validate; invalid rules are reported with file and field |
| 2 | `spike-model-endpoint` | Spike, no product code: does the endpoint list models; do all vendors answer in the OpenAI format; token usage in the response | 1 | one-page report in `docs/spikes/` |
| 3 | `add-model-access` | Model catalog (list or config), price list, gateway (one call per rule, forced JSON, read tools), cost estimate in USD, API key from environment / Windows credential store | 2 | fake endpoint tests: catalog, unknown model error, cost per call |
| 4 | `add-repo-cache` | One clone per repo and machine, incremental fetch, worktree per commit, size limit, cleanup | 0 | tests on a local bare repo: second run fetches only new commits |
| 5 | `add-gym-measure` | Baselines (synthetic demo PRs), ≥ 5 runs per model, gate 1 (≥ 4 of 5), result view with boxes, cheapest model proposal | 1, 3, 4 | demo rule measured against a fake model; view matches the design |
| 6 | `add-gym-release` | Gate 2 (counter-check), false positives as test cases, improvement loop, release commit (`observe` / `released`) | 5 | release refused at 3 of 5; release commit carries the measurement |
| 7 | `add-gym-discover` | Rule discovery from review comments, free text and architecture docs (incl. draw.io PNG); baseline search with cost confirmation | 5, 6 | each source produces a `draft` with baselines on synthetic data |
| 8 | `add-local-review` | Diff against target branch, rule selection by status/set/level, findings format, finding-by-finding approval, apply as PR comment | 1, 3, 4 | demo PR reviewed locally; approved finding posted to a fake host |
| 9 | `add-batch-review` | Scheduled run over open PRs (skip unchanged), overview, apply; quality report over a period (JSON/Markdown) | 8 | report over synthetic PRs; unchanged PR skipped |
| 10 | `add-pipeline` | Pipeline template, only `released`, comments, exit code gate | 8 | template run on a synthetic PR fails on `action_required` |
| 11 | `add-tray` | .NET tray (MCP tray standard): connections, credential store, scheduled task, PR drilldown, Allow/Ask/Block per user | 9 | follows the tray design; owner acceptance |

Rules for every change: English only, no project data (synthetic data under `demo/` only), every task states
how it is verified, tests run in CI (`Build and test (Windows)`).
