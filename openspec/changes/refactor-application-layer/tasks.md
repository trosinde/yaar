# Tasks: refactor-application-layer

## 1. Application layer
- [x] 1.1 Project `Yade.Application` (references Core and Copilot), in `Yade.slnx` and `build/sbom.slnf`. Verify: CI build.
- [x] 1.2 `YadeEnvironment`, `AzureConnection`; `ModelAccess` moved with a callback for the Copilot sign-in. Verify: CI build, `Yade.Cli.Tests`.
- [x] 1.3 Services `CacheService`, `StatsService`, `GymService`, `ReviewService`, `ProjectService`, `ModelService`, `SetupService`, `RuleConfigFile`. Verify: `ServiceTests`.

## 2. Command line
- [x] 2.1 `Yade.Cli` references only `Yade.Application`; every command uses the services; no infrastructure built in the command line. Verify: `ArchitectureTests`.
- [x] 2.2 Same output and exit codes. Verify: `Yade.Cli.Tests` unchanged and green.

## 3. Docs
- [x] 3.1 Decision 43, concept section 3a, roadmap 8c, `CLAUDE.md`, `docs/development.md`. Verify: review in the pull request.
