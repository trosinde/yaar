# Proposal: refactor-application-layer

## Why
About a third of `Yade.Cli` was workflow logic: choosing the model source (endpoint or GitHub Copilot) and its fallback,
the gym measurement with its limit of parallel measurements and status file, the review run with saving and usage
statistics, projects, model settings, setup and the wiring of HTTP, git and the repository cache. A tray, a web or a fat
client would have had to rebuild all of it. The owner wants clients that only do input and output (decision 43).

## What Changes
- New project `Yade.Application` between `Yade.Core` and the clients; references `Yade.Core` and `Yade.Copilot`.
- `YadeEnvironment`: environment variables, credential store and (for tests) the HTTP handler; builds HTTP clients,
  model access, repository cache and Azure DevOps connections.
- `ModelAccess` moves from the command line into `Yade.Application`; the Copilot sign-in reports page and code through a
  callback instead of a `TextWriter`.
- Services: `CacheService`, `StatsService`, `GymService`, `ReviewService`, `ProjectService`, `ModelService`,
  `SetupService`, plus `RuleConfigFile` for `yade.json`. They return records, report progress through typed events
  (`IProgress<GymEvent>`, callbacks), never write to a console and never ask the user.
- `Yade.Cli` references only `Yade.Application`; it parses arguments, asks the questions of the dialogues, prints and
  sets the exit code.
- New test project `Yade.Application.Tests`: architecture tests for the references and for infrastructure in the command
  line, plus service tests.
- Docs: decision 43, concept section 3a, roadmap 8c, `CLAUDE.md`, `docs/development.md`.

## Impact
No change in behaviour: every command prints the same text and returns the same exit code; `Yade.Cli.Tests` is
unchanged. The release package is the same `yade.exe`. Later clients (tray, decision 18 ff.; optionally web) build on
`Yade.Application`.
