# Development

## Requirements

| Tool | Version / note |
|---|---|
| Windows | x64 for the release (`yade.exe` and DPAPI key store); build and tests also run on Linux |
| .NET SDK | as in [`global.json`](../global.json) |
| PowerShell | 7 (`pwsh`) for the scripts in `build/` |
| Git | 2.44 or newer (the tests use local bare repositories) |
| Microsoft Edge | only for the manual as PDF; without Edge use `Build-Manual.ps1 -SkipPdf` |
| Node.js | 22, only for `openspec validate` |

Run YADE from the source without a release:

```powershell
function yade { dotnet run --project src/Yade.Cli -- @args }
```

## Build and test

```powershell
dotnet restore Yade.slnx
dotnet build Yade.slnx -c Release
dotnet test --solution Yade.slnx -c Release
npx @fission-ai/openspec@1.17.0 validate --all --strict
```

The tests (xUnit v3) use fakes for Azure DevOps and the model endpoint and local bare git repositories; they need no
network, no key and no Copilot sign-in. `Directory.Build.props` turns on the .NET analyzers (`latest-recommended`)
and code style; every warning breaks the build – the same settings as the owner's MCP servers.

`Directory.Build.targets` appends the commit (`git rev-parse HEAD`) to the version, so `yade --version` shows e.g.
`yade 0.0.0-dev+3b37958 (built ..., path)` for a local build and `yade 0.1.0+3b37958` for a release. Without git the
build still works, the version then has no commit.

## Projects and layers

| Project | Layer | References |
|---|---|---|
| `src/Yade.Core` | domain: rules, gym, review, cache, model gateway, statistics; no wiring | – |
| `src/Yade.Copilot` | GitHub Copilot as a second model source (`Microsoft.Copilot.SDK`) | Core |
| `src/Yade.Application` | workflows and wiring: `YadeEnvironment`, `ModelAccess`, one service per area (gym, review, projects, models, setup, stats, cache) | Core, Copilot |
| `src/Yade.Cli` | client: arguments, questions, text output, exit codes | Application |

A client never builds infrastructure itself (decision 43): it asks `YadeEnvironment` or a service. Services return
records, report progress as events and never write to a console; `tests/Yade.Application.Tests/ArchitectureTests.cs`
checks the references and the command line. A new client (tray, web) references only `Yade.Application`.

## Build the manual

```powershell
./build/Build-Manual.ps1            # artifacts/manual/Yade-Manual.html and .pdf (Windows with Edge)
./build/Build-Manual.ps1 -SkipPdf   # HTML only, any OS
```

`build/ManualBuilder` joins `docs/manual/index.md` (title page, everything before `## Contents`) and the chapters
`NN-name.md` into one HTML for A4: table of contents, page break per chapter, links between chapters as anchors, links
to other documents of `docs/` as their page on GitHub. Headless Edge prints it to PDF. CI builds the HTML for every
pull request (artifact `manual-html`); the release attaches `Yade-Manual-<version>.pdf` and puts it into the zip.

Writing the manual:

- For users, not for developers: what to click, what you see, what to do when it goes wrong. The manager comes first;
  the command line and the skills are in chapter 13 and the reference. How YADE works inside belongs in
  [architecture.md](architecture.md), not in the manual.
- Every chapter about a page of the manager shows a screenshot of it (see [Screenshots](#screenshots)).
- Only placeholders: `https://devops.example.local`, project `demo`, rules `DEMO-001`…, pull request `42`.
- Transcripts follow the real output; when an output or a message changes, change the chapter in the same pull request.
- `tests/Yade.Cli.Tests/ManualTests.cs` checks that every link points to an existing file, that `index.md` lists every
  chapter, and that every `yade …` command in the manual exists.

## Screenshots

The pictures of the manual (`docs/manual/images/`) and of the README (`docs/assets/`) are screenshots of the real
manager, as in the owner's MCP servers. `tools/Screenshots` (not in `Yade.slnx`, not shipped) starts the WPF views with
synthetic demo data – a git copy of `demo/`, a local code repository with pull requests, an in-memory Azure DevOps and
in-memory models – really measures, releases and reviews, and renders each page at twice the size:

```powershell
dotnet run -c Release --project tools/Screenshots -- .
```

The argument is the repository root. The workflow "Screenshots" runs the same on a Windows runner for every pull
request that changes the manager, `tools/Screenshots` or `demo/`, and uploads the pictures as artifact `screenshots`.
Started by hand with **commit** on a branch other than `main`, it commits changed pictures to that branch (push once
more afterwards, so the checks run on the new commit). [images/README.md](manual/images/README.md) lists the pictures.

## Build a release

Push a tag `v<major>.<minor>.<patch>[-pre]` (owner only). The workflow `release.yml` tests, publishes `yade.exe`
(self-contained, single file), signs it when the signing certificate secret exists (required for regular releases),
builds the manual PDF, packs the zip (`yade.exe`, skills, `docs` without the concept, `demo`, manual, license, README),
writes and scans the SBOM, and creates the GitHub release with checksums.

## Workflows

| Workflow | When | What |
|---|---|---|
| `ci.yml` | pull request, push to `main` | build and test (Windows), manual (HTML), OpenSpec validate |
| `security.yml` | pull request, push, weekly | CodeQL, dependency scan (SCA) |
| `release.yml` | tag `v*.*.*` | release as above |
| `screenshots.yml` | pull request that changes the manager, `tools/Screenshots` or `demo/`; by hand | renders the screenshots with `tools/Screenshots`, uploads them as artifact `screenshots`; by hand with "commit" also commits them to the branch |

## Project layout

| Path | Content |
|---|---|
| `src/Yade.Core` | rules, gym, review, model access, repository cache – no UI |
| `src/Yade.Copilot` | GitHub Copilot as a model source (Copilot SDK) |
| `src/Yade.Application` | workflows and wiring for all clients (decision 43) |
| `src/Yade.Cli` | the `yade` command line, setup, project dialogue |
| `src/Yade.Manager.Core` | view models of the manager, jobs, automation – tested on any OS |
| `src/Yade.Manager` | the WPF window, tray icon, Windows parts, updates |
| `skills/` | skills for OpenCode and GitHub Copilot CLI, installed by `yade setup` |
| `tests/` | `Yade.Core.Tests`, `Yade.Application.Tests`, `Yade.Cli.Tests`, `Yade.Manager.Tests` |
| `tools/Screenshots` | renders the real manager views to PNG for manual and README (not in `Yade.slnx`, not shipped) |
| `demo/` | synthetic rule repository, the only example data |
| `schemas/` | JSON schema of the rule header |
| `build/` | repository setup, manual builder, SBOM filter, signing certificate |
| `docs/` | manual, technical documents and the architecture (see [docs/README.md](README.md)) |
| `docs/assets/` | README pictures |
| `openspec/` | specs and changes |

## Way of working: spec-driven with OpenSpec

No code without a change under `openspec/changes/`. The order of the changes is the [roadmap](plan/roadmap.md); the
source is the [concept](konzept/yade-konzept.md). A change is proposed, approved by the owner, implemented in one
pull request, and archived after the owner's check. Every task says how it is verified. Decisions go to
[decisions.md](decisions.md) and are not asked again.

## Conventions

- Everything in English: code, specs, UI strings, messages, docs. The concept is in German.
- No project data: never real repositories, URLs, code, review comments, people or rules – only `demo/`.
- Never a real key or token in the repository, in tests or in logs.
- New packages only with the owner's consent; versions are pinned in `Directory.Packages.props`.

## Contributing

See [CONTRIBUTING.md](../CONTRIBUTING.md).
