# Architecture

How YAAR is built inside. For using YAAR, read the [user manual](manual/index.md); for building and releasing it,
[development.md](development.md). Every decision mentioned here is numbered in [decisions.md](decisions.md).

## Layers

```text
 Yaar.Manager (WPF window, tray)    Yaar.Cli (yaar.exe)        skills (OpenCode, Copilot CLI)
        │                                │                         │ run yaar
        ▼                                ▼                         ▼
 Yaar.Manager.Core (view models, jobs, automation, tested on any OS)
        │                                │
        └──────────────► Yaar.Application (workflows: projects, gym, review, reports, stats, setup) ◄──┘
                                         │
                                         ▼
                          Yaar.Core (domain: rules, cases, gym, review, models, Azure DevOps, cache)
                          Yaar.Copilot (GitHub Copilot as model backend, decision 32)
```

- **Yaar.Core** – the domain without user interface: rule format and loader, test cases, the gym (measure, gates,
  results), the reviewer, the model gateway, the Azure DevOps client, the repository cache, usage records.
- **Yaar.Application** – workflows and wiring (decision 43): one service per area (`ProjectService`, `GymService`,
  `TrainService`, `ReviewWorkflow`, `ReportingService`, `AutomationService`, `StatsService`, `SetupService`, …) on a
  `YaarEnvironment` (variables, key store, HTTP handler). New logic goes here, never into a client.
- **Clients** – `Yaar.Cli` and the manager only read input and show output. `Yaar.Manager.Core` holds the view models
  and is tested without Windows; `Yaar.Manager` holds the WPF views, the tray icon and the Windows parts (task
  scheduler, autostart, single instance, updates with Velopack).

`ArchitectureTests` checks the layers in every pull request: references, infrastructure, shared data read past the application
layer, and the list of files a client may write itself.

Manager and command line share the same files, so what one sets up the other sees; the manager reads them again when
its window is activated.

## How a review is made

1. The project names the code repository with its target branch and the rule folder with its branch. The rule folder
   must be on that branch; YAAR never switches it.
2. The pull request and its merge commits come from the Azure DevOps REST API (Windows sign-in, a personal access token
   in `YAAR_AZDO_TOKEN`, or the pipeline's `System.AccessToken`).
3. The repository cache (one bare clone per repository, [repo-cache.md](repo-cache.md)) fetches the two merge commits;
   only the changed files are read.
4. For each rule in review whose `applies_to` matches a changed file: one model call with the rule as system prompt and
   the diff as user prompt, plus a tool to read more of a file. A rule without a matching file costs nothing.
   Only rules without a valid result for the commit run (`ReviewSchedule.Missing`, change `rerun-missing-rules`): each run keeps the
   fingerprint of the rule text and the model. `ReviewMerge` joins the new results with the saved review; usage records and
   budgets see only what ran.
   `FindingGroupService` then groups findings with one cause (change `add-finding-groups`): `FindingGroups.Certain` without a
   model, the rest with one call per pull request that gets the findings as JSON, no diff. The groups stand beside the findings
   (`ReviewResult.Groups`), which stay complete; `FindingGroups.Fold` gives what a person decides, with the decisions made so
   far. The same findings are not asked twice.
5. The findings are saved per pull request under `reviews\` (the latest review) and once per source commit under
   `reviews\history\<repository>-pr<id>\` (at most 20, oldest removed), so the quality report can tell which findings were
   gone before the merge (change add-report-fixed-before-merge). Decisions (post, wrong, skip) are stored
   next to them, without code or finding text; a new commit makes the findings undecided again.
6. Posting writes one comment thread per finding, or per group, through the REST API; it is refused when the pull request changed
   since the review.

The overview (page "Last run", `yaar review overview`) is computed from the saved reviews without a model call, and
written as Markdown and as a self-contained HTML page.

## How the gym measures

A measurement runs every case of a rule five times per model, cheapest model first (prices from `models.json`). Gate 1:
every bad case found in at least 4 of 5 runs; gate 2: no finding on a good case. A model that can no longer pass is
stopped early; a run that cannot reach the model is retried three times and then counts neither way (`×`). Results are
written to `evaluation/results/<rule>/<time>.json` in the rule repository and committed with the release. Several
measurements can run at once; their status files lie in `gym-runs\`, so the manager and the command line see each
other's measurements. Details: [gym.md](gym.md).

## Diagrams

Change `add-drawio-review`, decision 126. `ChangeDiff` makes the change of a pull request for review and gym: `git diff`, and for a PNG
with a draw.io diagram one more hunk with the change of the diagram as text. `DrawioPng` finds the diagram in the text chunks of
the PNG and describes shapes and connections, sorted and without positions. `CommitFiles` gives the same text to `read_file`, to the check of
quotes (`CodeReference`) and to the excerpt of a finding. The files are untrusted: size limits before and after unpacking, no DTD and
no external parts in the XML, a damaged diagram never stops a review.

## Listing a folder

Change `add-list-folder`, decision 130. `ListFolderTool` gives the names directly in one folder. `CommitFiles.List` takes them from the tree of
the commit; the blobless clone has all trees, so nothing is fetched. `GymMeasure.UsesListFolder` decides from the text of the rule who gets the
tool, for review and gym alike. File names come from the author of the change, so the prompt marks them as data.

## Models

The model gateway speaks the OpenAI chat format to one endpoint for models of all vendors, or goes through the GitHub
Copilot SDK (`copilot/<id>`). With both sources on, the endpoint is asked first and the same model through Copilot
only when an endpoint call fails. Two ids are the same model when the part after the last `/` is equal, ignoring case
and `.`, `_`, `-`. The key is stored with DPAPI for the Windows user. Details: [model-access.md](model-access.md).

## The manager

- **Jobs** – everything longer than a moment runs through the `JobRegistry` on the thread pool and reports its step and
  part done on the UI thread; the ring and the jobs list read it. Every job is logged with duration and result.
- **Automation** – the `AutomationController` runs scheduled and polling reviews with budget and skip-unchanged. The
  schedule is one Windows task per time (`schtasks`, no admin rights) starting `YaarManager.exe --run-scheduled`; a
  running manager takes the run over through its single-instance channel.
- **Posting per author** – `posting.json` (Allow, Ask, Block); observe findings always wait for a person.
- **Updates** – Velopack; one package brings manager, `yaar.exe` and skills. The setup hooks add and remove the PATH
  entry, the autostart entry and the skills.
- **Reports** – computed by `ReportingService` from the saved reviews and decisions; review coverage reads the
  completed pull requests and their votes from Azure DevOps.

## YAAR Web

`src/Yaar.Web` (decision 81) is ASP.NET Core with Blazor components rendered on the server and references only
`Yaar.Application`. Its own parts:

- **Data** – `WebDb` (EF Core on SQLite, `/data/yaar.db`): Identity tables, `Projects`, `Memberships` (user, project,
  role) and `AuditEntries` (metadata only). The schema is created at the start; migrations come with the first change. The file runs
  in write-ahead-log mode and every connection waits up to 30 seconds for a busy database (`WebDb.ConnectionString`,
  `WebDb.PrepareAsync`, decision 111): readers never wait for the one writer.
- **Secrets** – `SecretBox` encrypts access tokens and API keys with ASP.NET Data Protection, keys in `/data/keys`.
- **Rights** – `Permissions` answers every question (see a project, edit it, manage members, start a review, see Train);
  pages check it on the server, the navigation hides what it refuses.
- **Gates** – `WebGates` leads every request to the first start while no user exists and a user with a one-time
  password to "Change password".
- **HTTPS** – `CertificateStore` makes the key and the self-signed certificate at the first start in `/data/tls`;
  Kestrel asks it for every connection, so a new certificate needs no restart.
- **Connection test** – `ConnectionCheckService` in the application layer checks repositories with the project's token
  and lists models with the project's key, never from the process environment.

- **Rule folder** – `ProjectWorkspace.SyncRules` puts the server's own commits on the newest rules (`RuleRepository.SyncKeepingLocal`),
  `Push` publishes through `PublishService` in Azure DevOps and pushes elsewhere; one git change at a time per folder
  (change `fix-web-rule-publish`).

The container: `src/Yaar.Web/Dockerfile` (base images fixed by digest, Dependabot proposes newer ones),
`deploy/web/docker-compose.yml` (built from source), command `yaar-web` (also `yaar-web reset-admin`). End-to-end tests
(`tests/Yaar.Web.EndToEnd`, Playwright) run in CI against the started container.

Every release brings the image (change publish-web-image): the job `web-image` of `release.yml` builds it, starts it,
scans it, pushes `ghcr.io/trosinde/yaar-web:<version>` and attaches `yaar-web-<version>-compose.yml` (from the template
`deploy/web/docker-compose.release.yml`, filled by `build/web-compose.sh` with version and digest),
`yaar-web-<version>-image.tar.gz` and `yaar-web-<version>-sbom.cdx.json`. The release stays a draft until the image
was started from the Compose file and from the loaded file. Both Compose files have the project name `yaar`, so the
volume `yaar_yaar-data` is the same for an image built from source and one from a release. The page shows the
informational version without the commit, e.g. `0.1.0-rc11`.

## Files

All under `%LOCALAPPDATA%\yaar` unless set otherwise by an environment variable; the list is in the
[reference](manual/15-reference.md#files-and-folders). The rule repository holds the rules, the cases, the gym results,
`yaar.json` (gym models, default model, levels, release thresholds, wiki link, triage) and the branch `yaar-stats` with the
usage records and the shared decisions on findings.

Several programs use them at once, so every shared file is read, written and locked through `SharedFile` (`Yaar.Core`, change
`lock-shared-files`): written next to the file and put in place in one step, changed under a lock in the folder `locks`.

## Shared decisions on findings

Deciding is one workflow for every client, `FindingDecisions` (change `unify-finding-decisions`, decision 97): it looks at the
decisions and at the YAAR comments on the pull request, posts, adds the test case or skips, takes back what the old decision did
and keeps the new one. A lock per pull request makes two people act one after the other. Where decisions are kept is
`ITriageStore`: the manager's store reads local and shared decisions and writes the local file, `LocalTriageStore` (command line)
uses the same file, `DbTriageStore` (YAAR Web) one row per finding. A finding is known by commit, rule, file, line and occurrence
(`TriageMatch`); `KeyOf` makes a short key of it for the web page. `ArchitectureTests` fails when a client does any of this itself.

Change `add-shared-triage`. `ReviewWorkflow.Decide` writes the decision to the local file next to the saved review
(`TriageStore`, now also the outbox) and pushes it in the background through `TriageSharing` into `triage/` of the branch
`yaar-stats` – one file per decision (`TriageRecord`), never changed, through `StatsBranch.Store` with its own clone below
`stats/triage`. `Sync` pushes what is left and reads the team's decisions at most once a minute. `TriageMatch` gives
each decision to the nearest finding of the same commit, rule and file within `triage.lineTolerance` lines, and turns YAAR
comments already on the pull request into "posted" (a closed YAAR thread counts as withdrawn). `Decide` on a decided
finding takes the old decision back first: the comment thread is answered and closed (`CloseThreadAsync`), the test case of
"wrong" (path kept in the record) is deleted and `RulePublisher` publishes the deletion. `Findings` returns every finding with its `TriageState`; `Queue` only
the open ones. The signed-in person comes from `connectionData` (`AzureDevOpsHost.CurrentUserAsync`). YAAR Web keeps its
decisions in its own database and shares them the same way (change `share-web-decisions`): `DecisionSharing` pushes new rows and reads the
team's decisions in the background, pages read what it found last, and `TriageMatch.Merge` joins both for every client.
`DecisionPlaces` gives rows from the time of numbers the place of their finding at the start.

## Shared review results

Change `add-review-results-sync`, decision 125. YAAR Web is the shared store of review results; it never posts for a
manager. `ReviewTransferService` (change `add-review-transfer`) is the one format and the one set of checks: the server
applies an upload with `Open(…, laterWinsOnSameCommit: true)` – the youngest review counts, also for the same commit – and
`Import`; a manager fetches with the normal rules (the same commit stays its own). `ReviewResultsSync` in `Yaar.Application`
holds the manager's side: `results-servers.json` next to `projects.json` (address, project name there, confirmed
fingerprint), the results key in the key store (`yaar/results/<project>`), `SyncAsync` (list, fetch new and newer, send own
reviews the list lacks in batches of 50, list again) and `ShareAsync`; the state of the last sync is
`reviews/sync/<project>.json`. There is no outbox of its own: "waiting" is computed from the server's last list.
`YaarEnvironment.CreateHttp(accept, timeout)` checks the certificate: what the system trusts, or exactly the confirmed
fingerprint (`ReviewResultsSync.Accepts`). The server side is `ResultsAccess` (bearer key, constant-time compare, 401/404)
and `ReviewUploads` in `Yaar.Web`; the key is `WebProject.ProtectedResultsKey`, protected like the webhook secret. The
manager's Open pull requests and the scheduled run (`AutomationService.Run`, before and after reviewing) call the same
`SyncAsync`; the settings export carries the servers and, with "Include keys", the keys (`TransferResultsServer`).

## Diagnostic log

`DiagnosticLog` writes one file per day for manager, installer and command line, masks keys and tokens, never throws,
and deletes files after 30 days.
