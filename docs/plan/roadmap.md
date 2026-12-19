# YADE – Roadmap of OpenSpec changes

Source: `docs/konzept/yade-konzept.md`. One change at a time: `/opsx:propose` → owner approves → `/opsx:apply`
→ pull request → `/opsx:archive`. The next change starts after the previous one is merged.
Changes are proposed from this list when their turn comes.

Status 2026-12-17: changes 0–4 are merged. Changes 1, 3 and 4 wait for the owner's local check against real data
(task 4.2 each); they are archived after that. Next: change 5.

| # | Change | Scope | Depends on | Done when | Status |
|---|---|---|---|---|---|
| 0 | `setup-repository` | Repository hardening like the owner's MCP servers, .NET skeleton | – | merged, `/setup-repository` audit all `OK` | merged (#1) |
| 1 | `add-rule-format` | Rule format (Markdown file per rule, front matter), schema, loader, `yade rules validate` | 0 | demo rules validate; invalid rules are reported with file and field | merged (#3, #4); owner check open |
| 2 | `spike-model-endpoint` | Spike, no product code: does the endpoint list models; do all vendors answer in the OpenAI format; token usage in the response | 1 | one-page report in `docs/spikes/` | done, report `docs/spikes/model-endpoint.md` (#6) |
| 3 | `add-model-access` | Model catalog from `/v1/models`, local price list, gateway (one call per rule, forced JSON, read tools), cost estimate in USD, API key from environment / Windows credential store | 2 | fake endpoint tests: catalog, unknown model error, cost per call | merged (#7–#9); owner check open |
| 4 | `add-repo-cache` | One clone per repo and machine, incremental fetch, worktree per commit, size limit, cleanup | 0 | tests on a local bare repo: second run fetches only new commits | merged (#5); owner check open |
| 5 | `add-gym-measure` | Test cases in `evaluation/expected-findings.md` (dry run and pull request references), ≥ 5 runs per model, gate 1 (≥ 4 of 5), result view with boxes, cheapest model proposal | 1, 3, 4 | demo rule measured against a fake model; view matches the design | merged (#11); owner check open |
| 6 | `add-gym-release` | Gate 2 (counter-check), false positives as test cases, improvement loop, level and severity proposal against the definitions in `yade.json` (decision 23), release commit (`observe` / `released`), gym skill for OpenCode / Copilot CLI | 5 | release refused at 3 of 5; release commit carries the measurement | merged (#12); owner check open |
| 8 | `add-local-review` | Skill: list open pull requests, apply one rule / a set / the active rules to a pull request (decision 21); diff against target branch, rule selection by status/set/level, findings format, finding-by-finding approval, apply as PR comment | 1, 3, 4 | demo PR reviewed locally; approved finding posted to a fake host | merged (#13); owner check open |
| 8a | `add-release` | Release package (`yade.exe`, Windows) on GitHub; `yade setup`: skills into OpenCode / Copilot CLI, first project (decision 26) | 8 | owner installs the release and runs `docs/try-it.md` | in progress |
| 8b | `add-rule-usage-stats` | Per-rule usage from every review (applicable, finding, tokens), local outbox, `yade stats collect` into branch `yade-stats` of the rule repository, `yade stats show` (decision 37) | 8 | records collected into a local bare rule repository; never-applicable rule marked | in progress |
| 8c | `add-direct-push` | Push usage after every review run, gym results and releases through a self-completing pull request, team cost overview (years, months, rules, models, projections, rule development) (decision 67) | 8b | owner check in tasks 5.1, 5.2 | in progress |
| 8c | `refactor-application-layer` | Layer `Yade.Application` between core and clients: workflows and wiring move out of the command line, which keeps input and output only (decision 43) | 8, 8b | `Yade.Cli.Tests` unchanged and green; architecture tests green | merged (#48) |
| 8d | `add-rule-examples`, `add-rule-wiki`, `change-finding-comment` | Synthetic bad and good example in each rule (decision 44), one wiki page per rule in the rule repository as code wiki (45), comment with severity, level, short description and wiki link (46) | 8c | demo examples and wiki pages generated; comment test with link | merged (#50) |
| 8e | `add-wiki-publish` | `yade rules wiki --publish` and "Publish wiki" in the manager: commit and push of the wiki folder, link template from the code wiki (decision 58); publishing the code wiki stays manual | 8d | push into a local bare repository; link from a fake wiki list | in progress |
| 9 | `add-batch-review` | Scheduled run over open PRs (skip unchanged), overview, apply; quality report over a period (JSON/Markdown). Run by hand over all open PRs with category/status filters and the overview matrix comes first with `add-review-batch-skill` (decision 42) | 8 | report over synthetic PRs; unchanged PR skipped | open |
| 7 | `add-rule-development` | Rule development: new rules from review comments, free text and architecture docs (incl. draw.io PNG); baseline search with cost confirmation (decision 31; improving an existing rule is `add-rule-improvement`) | 5, 6 | each source produces a `draft` with baselines on synthetic data | source "review comments" merged (`add-rule-discovery`, decision 66, #76); free text and architecture docs open |
| 10 | `add-pipeline` | Pipeline template, only `released`, comments, exit code gate | 8 | template run on a synthetic PR fails on `action_required` | in progress (#61) |
| 11a | `add-manager-shell` | YADE Manager phase 1: WPF window and tray on `Yade.Application`, areas Work and Reporting, project picker, search, setup assistant, settings, one Velopack setup with manager, `yade.exe` and skills, updates, diagnostic log (decisions 48–50) | 8c | CI green; owner installs the prerelease, updates it and runs the setup assistant | in progress (#52) |
| 11b | `add-manager-train` | Rules, gym, "Improve in OpenCode", release; responsive window (decisions 51, 52) | 11a | demo rule measured and released from the manager | in progress (#53) |
| 11c | `add-manager-review` | To do, open pull requests, run review, last run, finding queue with post/wrong/skip and stored decisions (decision 53); jobs list with steps and stop (`add-manager-progress`, #55) | 11b, 9 | review of the demo pull requests from the manager; findings decided and posted to a fake host | in progress (#54, #55) |
| 11d | `add-manager-automation` | Scheduled run, new pull requests by polling (decision 22), Allow/Ask/Block per user, notifications (decision 54) | 11c | scheduled run over synthetic pull requests; Ask shows a finding | in progress (#57) |
| 11e | `add-manager-reporting` | Quality report, rule effectiveness, review coverage (by path and team, no ranking of persons) | 11c, 8b | reports over synthetic data match the design | in progress (#60) |
| 11f | `restyle-manager-night-ops` | Night Ops look as binding guideline (decision 65): tokens, dark only, activity bar and status bar, all screens on the tokens, fixed test `DesignGuidelineTests` in every pull request | 11e | every screen passes the guideline test; owner checks the window against the design canvas | in progress |

Rules for every change: English only, no project data (synthetic data under `demo/` only), every task states
how it is verified, tests run in CI (`Build and test (Windows)`).
