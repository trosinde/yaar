# Development

## Requirements

| Tool | Version / note |
|---|---|
| Windows | x64 for the release (`yaar.exe` and DPAPI key store); build and tests also run on Linux |
| .NET SDK | as in [`global.json`](../global.json) |
| PowerShell | 7 (`pwsh`) for the scripts in `build/` |
| Git | 2.44 or newer (the tests use local bare repositories) |
| Microsoft Edge | only for the manual as PDF; without Edge use `Build-Manual.ps1 -SkipPdf` |
| Node.js | 22, only for `openspec validate` |

Run YAAR from the source without a release:

```powershell
function yaar { dotnet run --project src/Yaar.Cli -- @args }
```

## Build and test

```powershell
dotnet restore Yaar.slnx
dotnet build Yaar.slnx -c Release
dotnet test --solution Yaar.slnx -c Release
npx @fission-ai/openspec@1.17.0 validate --all --strict
```

The tests (xUnit v3) use fakes for Azure DevOps and the model endpoint and local bare git repositories; they need no
network, no key and no Copilot sign-in. `Directory.Build.props` turns on the .NET analyzers (`latest-recommended`)
and code style; every warning breaks the build – the same settings as the owner's MCP servers.

`Directory.Build.targets` appends the commit (`git rev-parse HEAD`) to the version, so `yaar --version` shows e.g.
`yaar 0.0.0-dev+3b37958 (built ..., path)` for a local build and `yaar 0.1.0+3b37958` for a release. Without git the
build still works, the version then has no commit.

## Projects and layers

| Project | Layer | References |
|---|---|---|
| `src/Yaar.Core` | domain: rules, gym, review, cache, model gateway, statistics; no wiring | – |
| `src/Yaar.Copilot` | GitHub Copilot as a second model source (`Microsoft.Copilot.SDK`) | Core |
| `src/Yaar.Application` | workflows and wiring: `YaarEnvironment`, `ModelAccess`, one service per area (gym, review, projects, models, setup, stats, cache) | Core, Copilot |
| `src/Yaar.Cli` | client: arguments, questions, text output, exit codes | Application |

A client never builds infrastructure itself (decision 43): it asks `YaarEnvironment` or a service. Services return
records, report progress as events and never write to a console; `tests/Yaar.Application.Tests/ArchitectureTests.cs`
checks the references and the command line. A new client (tray, web) references only `Yaar.Application`.

## Build the manual

```powershell
./build/Build-Manual.ps1            # artifacts/manual/Yaar-Manual.html and .pdf (Windows with Edge)
./build/Build-Manual.ps1 -SkipPdf   # HTML only, any OS
```

`build/ManualBuilder` joins `docs/manual/index.md` (title page, everything before `## Contents`) and the chapters
`NN-name.md` into one HTML for A4: table of contents, page break per chapter, links between chapters as anchors, links
to other documents of `docs/` as their page on GitHub. Headless Edge prints it to PDF. CI builds the HTML for every
pull request (artifact `manual-html`); the release attaches `Yaar-Manual-<version>.pdf` and puts it into the zip.

Writing the manual:

- For users, not for developers: what to click, what you see, what to do when it goes wrong. The manager comes first;
  the command line and the skills are in chapter 13 and the reference. How YAAR works inside belongs in
  [architecture.md](architecture.md), not in the manual.
- Every chapter about a page of the manager shows a screenshot of it (see [Screenshots](#screenshots)).
- Only placeholders: `https://devops.example.local`, project `demo`, rules `DEMO-001`…, pull request `42`.
- Transcripts follow the real output; when an output or a message changes, change the chapter in the same pull request.
- `tests/Yaar.Cli.Tests/ManualTests.cs` checks that every link points to an existing file, that `index.md` lists every
  chapter, that every `yaar …` command in the manual exists and that every picture is shown somewhere.

### Docs follow the change

Every pull request that changes what users see – `src/Yaar.Manager*`, `src/Yaar.Cli`, `skills/`, `templates/` – also
changes `README.md` or `docs/manual/*.md`. The step "Docs follow the change" of the required check "OpenSpec validate"
(`build/check-docs.py`) fails otherwise. If a change really does not touch the docs (an internal refactoring), its
OpenSpec change says so in `tasks.md` with a line `- [x] Docs: not affected – <reason>`. Pictures do not count as a
docs update: they come by themselves after the merge (below).

## Screenshots

The pictures of the manual (`docs/manual/images/`) and of the README (`docs/assets/`) are screenshots of the real
manager, as in the owner's MCP servers. `tools/Screenshots` (not in `Yaar.slnx`, not shipped) starts the WPF views with
synthetic demo data – a git copy of `demo/`, a local code repository with pull requests, an in-memory Azure DevOps and
in-memory models – really measures, releases and reviews, and renders each page at twice the size:

```powershell
dotnet run -c Release --project tools/Screenshots -- .
```

The argument is the repository root.

The pictures of YAAR Web (`web-*.png`, manual chapter 16) show only the pages the manager does not have. The job
"Render web screenshots (Windows)" publishes `src/Yaar.Web`, starts it on a fresh data folder on the Windows runner
(Windows fonts, as in the users' browsers) and runs the stage "screenshots" of `tests/Yaar.Web.EndToEnd`
(`ScreenshotTests`), which writes the pictures to `YAAR_WEB_SCREENSHOTS`.

Nobody needs to run either by hand – the workflow "Screenshots" keeps the pictures up to date:

| When | What it does |
|---|---|
| pull request that changes the manager, YAAR Web, `tools/Screenshots` or `demo/` | renders the pictures and uploads them as artifact `screenshots` – shows that the tool still runs with the change; commits nothing, so parallel pull requests never conflict on pictures |
| merge of such a change into `main` | renders again; when a picture changed, puts them on the branch `bot/screenshots`, opens or updates its pull request "Screenshots: rendered again …" and squash-merges it when its checks are green, see below (main moved on meanwhile: updates the branch and checks again, up to three times) |
| by hand on `main` | the same as a merge |
| by hand on another branch with **commit** | commits the pictures to that branch (push once more afterwards, so the checks run on the new commit) |

GitHub holds the checks of a pull request that a workflow made with its own token, until a person approves them; checks
started with a dispatch do not count for the branch protection. So there are two ways:

- **With the secret `SCREENSHOTS_TOKEN`** the pictures reach `main` by themselves. The owner creates a fine-grained
  personal access token (GitHub › Settings › Developer settings) for this repository only, with *Contents* and *Pull
  requests* read and write and *Actions* read, and stores it under the repository's Settings › Secrets and variables ›
  Actions. It expires; then the second way applies again until it is renewed. Pull requests from forks never see it.
- **Without it** the job ends with the warning "Screenshots wait for the owner": open the pull request, choose
  **Approve workflows to run**, and squash-merge it when the checks are green.

The job also needs the repository setting "Allow GitHub Actions to create and approve pull requests";
`build/RepositoryState.ps1` sets it (`/setup-repository`). Without it, it stops with that message. Renders differ in
times and durations, so every merge that changes the manager brings one screenshot pull request.
[images/README.md](manual/images/README.md) lists the pictures.

## Build a release

Push a tag `v<major>.<minor>.<patch>[-pre]` (owner only). The workflow `release.yml` tests, publishes `yaar.exe`
(self-contained, single file), signs it when the signing certificate secret exists (required for regular releases),
builds the manual PDF, packs the zip (`yaar.exe`, skills, `docs` without the concept, `demo`, manual, license, README),
writes and scans the SBOM, checks the files with `build/Test-ReleaseFiles.ps1`, and creates the GitHub release with
checksums as a draft. The second job `web-image`
(Linux) builds the image of YAAR Web, starts it on a fresh volume, writes its SBOM and scans it (Grype, high and critical
with a fix), saves it as `yaar-web-<version>-image.tar.gz` (below 2 GiB), pushes `ghcr.io/trosinde/yaar-web:<version>`,
writes `yaar-web-<version>-compose.yml` with version and digest (`build/web-compose.sh`), starts the image from that file
and again from the loaded image file with `--pull never` (each start is checked by `build/check-web-started.sh`: `/health`
answers and style sheets and script arrive with content), uploads the three files, adds them to the checksums, checks
them (`build/check-web-release.sh`) and only then takes the draft flag off (change publish-web-image). When it fails,
"Re-run failed jobs" continues with the same draft. After the first release the package `yaar-web` has to be made
public once in its settings on GitHub; until then servers fetch it only after `docker login ghcr.io`.

The check stops the release before anything is published (change finish-yaar-deliverables):

- **Names.** Every file starts with `yaar-`, `Yaar-` or `YaarManager-`, or is one of `RELEASES`, `releases.win.json`,
  `assets.win.json` and `SHA256SUMS.txt`.
- **Signer.** The setup, `YaarManager.exe`, `yaar.exe` and every `Yaar.*.dll` are signed with the certificate whose public
  part is `build/signing/Yaar.cer`; the script compares the thumbprint of the signer, not the status, because the
  self-signed certificate is not trusted on the runner. Without the signing secret a pre-release stays unsigned and only
  the names are checked.

Run it on a release folder by hand:

```powershell
pwsh ./build/Test-ReleaseFiles.ps1 -Folder <release folder> -Binaries <yaar.exe>, <YaarManager.exe>, <Yaar.*.dll> -Certificate build/signing/Yaar.cer
```

### Renew the signing certificate

Only the owner, in a local session with `gh` admin rights:

1. `pwsh ./build/Setup-Repository.ps1 -SigningOnly -RenewCertificate`. The script makes the certificate `CN=YAAR` in
   memory, sets `SIGNING_PFX_BASE64` and `SIGNING_PFX_PASSWORD` through stdin and writes only the public part
   `build/signing/Yaar.cer`. Never export the PFX, print it or put it into a file, a chat or a pull request.
2. In the same pull request: the new row in `SECURITY.md` with subject, thumbprint and last day
   (`SigningCertificateTests` checks it).
3. The secrets change at once, `Yaar.cer` only with the merge: push no tag in between. If it happens anyway, the check
   stops the release with both thumbprints.

Whoever trusts the old certificate on a computer has to trust the new one; files signed before stay validly signed.

### Release checklist

Before the tag, the owner checks:

1. **List prices.** Compare `src/Yaar.Core/Models/ReferencePrices.cs` with the price pages named in the class
   ([Anthropic](https://platform.claude.com/docs/en/about-claude/pricing),
   [OpenAI](https://developers.openai.com/api/docs/pricing)); update the prices and `AsOf` in a pull request when they
   changed (decision 61).
2. **Open changes.** Tasks of the changes in the release that wait for the owner (`- [ ]` with "owner" in
   `openspec/changes/*/tasks.md`) are done or knowingly left for later.
3. **CI on `main`** is green, including the screenshots job.

## Workflows

| Workflow | When | What |
|---|---|---|
| `ci.yml` | pull request, push to `main`, dispatch | build and test (Windows), manual (HTML), YAAR Web end-to-end (Linux) with the Compose file of a release and the way without registry, OpenSpec validate with "Docs follow the change" on pull requests |
| `security.yml` | pull request, push, weekly | CodeQL, dependency scan (SCA) |
| `release.yml` | tag `v*.*.*` | release as above: job `release` (Windows, draft), job `web-image` (Linux, image of YAAR Web, publishes the draft) |
| `screenshots.yml` | pull request or merge to `main` that changes the manager, `tools/Screenshots` or `demo/`; by hand | renders the screenshots with `tools/Screenshots`; on a pull request as artifact `screenshots`; after a merge it brings changed pictures to `main` through the pull request from `bot/screenshots` (see [Screenshots](#screenshots)) |

## Project layout

| Path | Content |
|---|---|
| `src/Yaar.Core` | rules, gym, review, model access, repository cache – no UI |
| `src/Yaar.Copilot` | GitHub Copilot as a model source (Copilot SDK) |
| `src/Yaar.Application` | workflows and wiring for all clients (decision 43) |
| `src/Yaar.Cli` | the `yaar` command line, setup, project dialogue |
| `src/Yaar.Manager.Core` | view models of the manager, jobs, automation – tested on any OS |
| `src/Yaar.Manager` | the WPF window, tray icon, Windows parts, updates |
| `skills/` | skills for OpenCode and GitHub Copilot CLI, installed by `yaar setup` |
| `tests/` | `Yaar.Core.Tests`, `Yaar.Application.Tests`, `Yaar.Cli.Tests`, `Yaar.Manager.Tests` |
| `tools/Screenshots` | renders the real manager views to PNG for manual and README (not in `Yaar.slnx`, not shipped) |
| `demo/` | synthetic rule repository, the only example data |
| `schemas/` | JSON schema of the rule header |
| `build/` | repository setup, manual builder, SBOM filter, signing certificate |
| `docs/` | manual, technical documents and the architecture (see [docs/README.md](README.md)) |
| `docs/assets/` | README pictures |
| `openspec/` | specs and changes |

## Way of working: spec-driven with OpenSpec

No code without a change under `openspec/changes/`. The order of the changes is the [roadmap](plan/roadmap.md); the
source is the [concept](konzept/yaar-konzept.md). A change is proposed, approved by the owner, implemented in one
pull request, and archived after the owner's check. Every task says how it is verified. Decisions go to
[decisions.md](decisions.md) and are not asked again.

## Conventions

- Everything in English: code, specs, UI strings, messages, docs. The concept is in German.
- No project data: never real repositories, URLs, code, review comments, people or rules – only `demo/`.
- Never a real key or token in the repository, in tests or in logs.
- New packages only with the owner's consent; versions are pinned in `Directory.Packages.props`.

## Contributing

See [CONTRIBUTING.md](../CONTRIBUTING.md).

## Context of a rule

`ReferenceContextTests` reviews the small pull requests in `demo/reference/cases/` with a stand-in for the model and checks what a rule gets to
see: texts that must stand in the diff, texts that must not, files `read_file` must return, and names `list_folder` must
return. When a test turns red, either the change took
something away from the rules, or the new view is meant: then change `case.json` in the same pull request and say why.
