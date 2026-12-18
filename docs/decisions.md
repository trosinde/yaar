# Decisions

Decisions made by the owner. Read this before proposing a change; do not ask again what is decided here.
New decisions are added at the end with date and number; a changed decision gets a new entry that names the old one.

| # | Date | Decision |
|---|---|---|
| 1 | 2026-12-17 | Repository `trosinde/yade`, public, hardened like the owner's MCP servers. Repository settings only via `/setup-repository` (owner). |
| 2 | 2026-12-17 | No project data ever: no real repositories, URLs, code, review comments, people, rules, prices or endpoint data. Only synthetic data under `demo/`. Checks against real data run on the owner's machine (task "owner" in each change). |
| 3 | 2026-12-17 | .NET 10, C#. `Yade.Core` plus command line `yade` (`Yade.Cli`). Tray comes last, in .NET, following the owner's MCP tray standard. |
| 4 | 2026-12-17 | OpenSpec for every change, no code without a change. One change at a time, order in `docs/plan/roadmap.md`. |
| 5 | 2026-12-17 | Language: concept in German, everything else in English. |
| 6 | 2026-12-17 | Local use from OpenCode and GitHub Copilot CLI; if the display needs a compromise, OpenCode wins. The pipeline calls the command line. |
| 7 | 2026-12-17 | Model access: one API key for all use cases, one endpoint in the OpenAI format, models of several vendors. Key from an environment variable or encrypted in the Windows store, never in files, logs or tests. |
| 8 | 2026-12-17 | Costs are estimated from tokens with a local price list, in USD. No admin key; the endpoint delivers no prices. |
| 9 | 2026-12-17 | Model per rule (`model`), taken from the catalog (`/v1/models`, ids exactly as listed). Unknown model is an error, never a silent fallback. |
| 10 | 2026-12-17 | Rule format: the existing one, one Markdown file per rule under `rules/<category>/`. YADE adds optional `model`, `status`, `sets`. |
| 11 | 2026-12-17 | Rule status `draft`, `observe`, `released`, `deprecated`, kept in the rule file, so the rule repository shares it. Missing status means `draft`. `observe` runs only locally and never comments automatically. |
| 12 | 2026-12-17 | Repository cache: one clone per repository and machine (blobless), fetch only what is missing, one worktree per commit, git command line, no credentials in URLs. |
| 13 | 2026-12-17 | Test cases of a rule live in one file in the rule repository, `evaluation/expected-findings.md`: bad cases (must find) and good cases (must not find). |
| 14 | 2026-12-17 | Test cases are a dry run with synthetic files or a reference to a real pull request. Real pull requests are not a must (a rule from free text often has none yet) but an advantage; the result shows whether any were used. In this repository: dry runs only. |
| 15 | 2026-12-17 | Minimum before measuring: one bad and one good case per rule; the rule repository may raise it. |
| 16 | 2026-12-17 | Gym gate 1: at least 4 of 5 runs per model hit every bad case; the cheapest passing model is proposed. Gate 2 (no false positives on good cases) and the release commit come with `add-gym-release`. |
| 17 | 2026-12-17 | Quality report: a report only, no comments, `released` rules only. Scheduled runs are started by the operating system's task scheduler. |
| 18 | 2026-12-17 | Tray: comments are posted as the user running the tray (no technical user). Allow / Ask / Block per pull request author, stored locally for the tray user. |
| 19 | 2026-12-17 | Gym models: a defined comparison set in the rule repository's `yade.json` (`gym.models`), measured together with the rule's own model. `--models` on the command line overrides it for one run. |
| 20 | 2026-12-17 | No own UI before the tray. Local use runs through OpenCode and Copilot CLI skills. |
| 21 | 2026-12-17 | Local review in OpenCode: a skill lists the open pull requests; then "apply rule X to pull request Y" or "apply the active rules to pull request Y". |
| 22 | 2026-12-17 | New pull requests are detected by polling with a configurable interval (Azure DevOps Server on premises). A service hook (webhook) is only a later option. Both belong to the tray, not to the command line. |
| 23 | 2026-12-17 | Consistent classification: `yade.json` holds a short definition with examples for every level and severity. On release the tool proposes level and severity with a one-sentence reason and the most similar released rules; the owner confirms or changes. Part of `add-gym-release`. |
| 24 | 2026-12-17 | Local review comes before rule discovery, so the owner can test the whole chain (rules, gym, review) in one go. Rule discovery comes after running rules on new pull requests (batch review), still before the tray; first the complete pass with the existing rules. |
| 25 | 2026-12-17 | Projects (name, repository, rule folder) are saved per user in `projects.json`; `--project` replaces the folder and repository in every command. `yade rules list` shows which rules still need cases, measuring or release. |
| 26 | 2026-12-17 | Delivery: a release package with `yade.exe`; `yade setup` puts the skills into OpenCode and Copilot CLI and creates the first project. This is a first step; later the tray manager hands out the skills and prompts, as for the MCP servers. |
| 27 | 2026-12-18 | `yade projects add` is a guided dialogue: code repository and target branch (only pull requests into it are reviewed), rule repository by URL or folder and rule branch, gym models, summary, save. No local clone of the code (the cache fetches it). The command is `yade projects`, no `project` alias. |
| 28 | 2026-12-18 | Rule overview is a fixed table, not an agent summary: `yade rules list --table` (one table per category, numbered rows, "In review" = enabled and observe or released, last measurement with quality); skills show it unchanged and let the user pick by number. No new status terms. |
| 29 | 2026-12-18 | Rule development on a pull request is its own skill `yade-develop`: run one rule of any status, `yade review show` prints each finding with the code and the line marked, wrong findings become good cases, missed problems bad cases (`yade review missed`), improve, run again; this skill never posts. `apply` stays technically possible for any status; posting is the review skill after release. |
| 30 | 2026-12-18 | Gym and review read pull requests without a working copy: `git diff` and single-file reads in the blobless clone, so only changed files (and files the model asks for) are fetched. Worktrees stay for `RepoCache.Checkout` but are no longer used by gym or review. |
| 31 | 2026-12-18 | Naming: **rule improvement** (skill `yade-improve`, change `add-rule-improvement`) sharpens an existing rule on a pull request; **rule development** (roadmap 7, `add-rule-development`) defines new rules from review comments, free text or architecture docs. Setup removes the old skill `yade-develop`. |
| 32 | 2026-12-18 | Second model source: the user's own GitHub Copilot license through the Copilot SDK (`Microsoft.Copilot.SDK`, only in project `Yade.Copilot`), switched on with `yade models copilot on`, models `copilot/<id>`. Owner reason: the shared key hit its token limit, and local runs on several computers must not all spend the shared key. Each call is a Copilot session with only YADE's read tools; other permissions are refused. Overrides the "one API key only" part of decision 1/3 for local use; the pipeline keeps the endpoint. |
| 33 | 2026-12-18 | Model ids across providers: rules keep the released id; YADE resolves it by name (after the last `/`, lower case, `.`/`_` as `-`) to the same model of the configured provider, preferring GitHub Copilot when both are on. Training with Copilot and running in the pipeline on the endpoint therefore use the same model without renaming rules. `yade setup` asks for the model source (endpoint, Copilot, both). |
| 34 | 2026-12-18 | Gym cost strategy: cheapest model first, the next only when it fails gate 1 or gate 2; a model stops early once its result can no longer pass, and the result says why. Passing models always run all runs, so the statement holds. The proposal is the cheapest fully measured model passing gate 1; gate 2 stays a release check. `--all` measures everything. |
