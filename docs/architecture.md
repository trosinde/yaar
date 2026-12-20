# Architecture

How YADE is built inside. For using YADE, read the [user manual](manual/index.md); for building and releasing it,
[development.md](development.md). Every decision mentioned here is numbered in [decisions.md](decisions.md).

## Layers

```text
 Yade.Manager (WPF window, tray)    Yade.Cli (yade.exe)        skills (OpenCode, Copilot CLI)
        │                                │                         │ run yade
        ▼                                ▼                         ▼
 Yade.Manager.Core (view models, jobs, automation, tested on any OS)
        │                                │
        └──────────────► Yade.Application (workflows: projects, gym, review, reports, stats, setup) ◄──┘
                                         │
                                         ▼
                          Yade.Core (domain: rules, cases, gym, review, models, Azure DevOps, cache)
                          Yade.Copilot (GitHub Copilot as model backend, decision 32)
```

- **Yade.Core** – the domain without user interface: rule format and loader, test cases, the gym (measure, gates,
  results), the reviewer, the model gateway, the Azure DevOps client, the repository cache, usage records.
- **Yade.Application** – workflows and wiring (decision 43): one service per area (`ProjectService`, `GymService`,
  `TrainService`, `ReviewWorkflow`, `ReportingService`, `AutomationService`, `StatsService`, `SetupService`, …) on a
  `YadeEnvironment` (variables, key store, HTTP handler). New logic goes here, never into a client.
- **Clients** – `Yade.Cli` and the manager only read input and show output. `Yade.Manager.Core` holds the view models
  and is tested without Windows; `Yade.Manager` holds the WPF views, the tray icon and the Windows parts (task
  scheduler, autostart, single instance, updates with Velopack).

Manager and command line share the same files, so what one sets up the other sees; the manager reads them again when
its window is activated.

## How a review is made

1. The project names the code repository with its target branch and the rule folder with its branch. The rule folder
   must be on that branch; YADE never switches it.
2. The pull request and its merge commits come from the Azure DevOps REST API (Windows sign-in, a personal access token
   in `YADE_AZDO_TOKEN`, or the pipeline's `System.AccessToken`).
3. The repository cache (one bare clone per repository, [repo-cache.md](repo-cache.md)) fetches the two merge commits;
   only the changed files are read.
4. For each rule in review whose `applies_to` matches a changed file: one model call with the rule as system prompt and
   the diff as user prompt, plus a tool to read more of a file. A rule without a matching file costs nothing.
5. The findings are saved per pull request under `reviews\` (the latest review) and once per source commit under
   `reviews\history\<repository>-pr<id>\` (at most 20, oldest removed), so the quality report can tell which findings were
   gone before the merge (change add-report-fixed-before-merge). Decisions (post, wrong, skip) are stored
   next to them, without code or finding text; a new commit makes the findings undecided again.
6. Posting writes one comment thread per finding through the REST API; it is refused when the pull request changed
   since the review.

The overview (page "Last run", `yade review overview`) is computed from the saved reviews without a model call, and
written as Markdown and as a self-contained HTML page.

## How the gym measures

A measurement runs every case of a rule five times per model, cheapest model first (prices from `models.json`). Gate 1:
every bad case found in at least 4 of 5 runs; gate 2: no finding on a good case. A model that can no longer pass is
stopped early; a run that cannot reach the model is retried three times and then counts neither way (`×`). Results are
written to `evaluation/results/<rule>/<time>.json` in the rule repository and committed with the release. Several
measurements can run at once; their status files lie in `gym-runs\`, so the manager and the command line see each
other's measurements. Details: [gym.md](gym.md).

## Models

The model gateway speaks the OpenAI chat format to one endpoint for models of all vendors, or goes through the GitHub
Copilot SDK (`copilot/<id>`). With both sources on, the endpoint is asked first and the same model through Copilot
only when an endpoint call fails. Two ids are the same model when the part after the last `/` is equal, ignoring case
and `.`, `_`, `-`. The key is stored with DPAPI for the Windows user. Details: [model-access.md](model-access.md).

## The manager

- **Jobs** – everything longer than a moment runs through the `JobRegistry` on the thread pool and reports its step and
  part done on the UI thread; the ring and the jobs list read it. Every job is logged with duration and result.
- **Automation** – the `AutomationController` runs scheduled and polling reviews with budget and skip-unchanged. The
  schedule is one Windows task per time (`schtasks`, no admin rights) starting `YadeManager.exe --run-scheduled`; a
  running manager takes the run over through its single-instance channel.
- **Posting per author** – `posting.json` (Allow, Ask, Block); observe findings always wait for a person.
- **Updates** – Velopack; one package brings manager, `yade.exe` and skills. The setup hooks add and remove the PATH
  entry, the autostart entry and the skills.
- **Reports** – computed by `ReportingService` from the saved reviews and decisions; review coverage reads the
  completed pull requests and their votes from Azure DevOps.

## YADE Web

`src/Yade.Web` (decision 81) is ASP.NET Core with Blazor components rendered on the server and references only
`Yade.Application`. Its own parts:

- **Data** – `WebDb` (EF Core on SQLite, `/data/yade.db`): Identity tables, `Projects`, `Memberships` (user, project,
  role) and `AuditEntries` (metadata only). The schema is created at the start; migrations come with the first change.
- **Secrets** – `SecretBox` encrypts access tokens and API keys with ASP.NET Data Protection, keys in `/data/keys`.
- **Rights** – `Permissions` answers every question (see a project, edit it, manage members, start a review, see Train);
  pages check it on the server, the navigation hides what it refuses.
- **Gates** – `WebGates` leads every request to the first start while no user exists and a user with a one-time
  password to "Change password".
- **HTTPS** – `CertificateStore` makes the key and the self-signed certificate at the first start in `/data/tls`;
  Kestrel asks it for every connection, so a new certificate needs no restart.
- **Connection test** – `ConnectionCheckService` in the application layer checks repositories with the project's token
  and lists models with the project's key, never from the process environment.

The container: `src/Yade.Web/Dockerfile`, `deploy/web/docker-compose.yml`, command `yade-web` (also `yade-web
reset-admin`). End-to-end tests (`tests/Yade.Web.EndToEnd`, Playwright) run in CI against the started container.

## Files

All under `%LOCALAPPDATA%\yade` unless set otherwise by an environment variable; the list is in the
[reference](manual/15-reference.md#files-and-folders). The rule repository holds the rules, the cases, the gym results,
`yade.json` (gym models, default model, levels, release thresholds, wiki link, triage) and the branch `yade-stats` with the
usage records and the shared decisions on findings.

## Shared decisions on findings

Change `add-shared-triage`. `ReviewWorkflow.Decide` writes the decision to the local file next to the saved review
(`TriageStore`, now also the outbox) and pushes it in the background through `TriageSharing` into `triage/` of the branch
`yade-stats` – one file per decision (`TriageRecord`), never changed, through `StatsBranch.Store` with its own clone below
`stats/triage`. `Sync` pushes what is left and reads the team's decisions at most once a minute. `TriageMatch` gives
each decision to the nearest finding of the same commit, rule and file within `triage.lineTolerance` lines, and turns YADE
comments already on the pull request into "posted" (a closed YADE thread counts as withdrawn). `Decide` on a decided
finding takes the old decision back first: the comment thread is answered and closed (`CloseThreadAsync`), the test case of
"wrong" (path kept in the record) is deleted and `RulePublisher` publishes the deletion. `Findings` returns every finding with its `TriageState`; `Queue` only
the open ones. The signed-in person comes from `connectionData` (`AzureDevOpsHost.CurrentUserAsync`). YADE Web keeps its
decisions in its own database.

## Diagnostic log

`DiagnosticLog` writes one file per day for manager, installer and command line, masks keys and tokens, never throws,
and deletes files after 30 days.
