# Design: refactor-application-layer

## D1 Layers
```
Yade.Cli   Yade.Tray (later)   Yade.Web (optional)     input and output only
        \        |        /
          Yade.Application                              workflows, wiring, settings
          /            \
   Yade.Copilot ───→ Yade.Core                          domain, no wiring
```
Rules, checked by `ArchitectureTests`:
1. `Yade.Core` references no other YADE project and does not know Copilot.
2. `Yade.Copilot` references only `Yade.Core`.
3. `Yade.Application` references `Yade.Core` and `Yade.Copilot`.
4. A client references only `Yade.Application`. It may use core types as data, but never builds infrastructure
   (`GitRunner`, `RepoCache`, `HttpClient`, `ModelGateway`, `CopilotBackend`, `AzureDevOpsHost`, …).

## D2 Service contracts
- Constructed with a `YadeEnvironment`; static where a step needs no environment.
- Results are records (`GymPreparation`, `ReviewPlan`, `ReviewSaved`, `StatsCollectResult`, `RulesOverview`, …).
- Long runs report progress: `GymService.Run` takes an `IProgress<GymEvent>` (`GymRunFinished` with done, total and the
  remaining time, `GymCasePreparing`, `GymCacheMessage`); events arrive one at a time. Posting comments and adding test
  cases call back after each step, so a client shows what is done before a later step fails.
- Errors are exceptions of the same types as before (`InvalidOperationException`, `ArgumentException`, …) or result
  fields where the command line printed several lines (`GymPreparation.Problems`).
- No console, no `TextWriter`, no prompts, no exit codes.

## D3 Steps with a dialogue
Questions stay in the client (`ProjectDialog`, `ModelSelection`, the setup steps). The checks and writes behind each
answer are services: branches and rule clones (`ProjectService.Rules`, `AzureConnection`), `ProjectService.CheckRules`,
`RuleConfigFile`, `SetupService.SetModelSource` / `SetEndpoint` / `StoreKey`, `SetupService.CheckModels`. A tray asks the
same questions in its own UI.

## D4 What stays in the command line
Argument parsing, usage text, table rendering (`TextTable`), the version of the running `yade.exe` (`SetupCommand.Version`,
passed into `ReviewService.Save` for usage records) and `Reporter<T>`, which reports progress synchronously so lines keep
their order (`Progress<T>` would post to the thread pool).
