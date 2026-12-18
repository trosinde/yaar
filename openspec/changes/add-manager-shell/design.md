# Design: add-manager-shell

## Context
- Layers since decision 43: `Yade.Core`, `Yade.Application` (services return records, report progress as events,
  never ask), clients only for input and output. `Yade.Cli` is the only client today.
- The owner's MCP managers (reference: `trosinde/polarion-mcp`) are WPF apps split into `<Product>.Manager`
  (window, tray, Velopack, Windows only) and `<Product>.Manager.Core` (view models, MVVM helpers, services; plain
  `net10.0`), with tray and updates following the project documents "Tray-Standard der MCP-Familie" and
  "Update-Standard der MCP-Familie".
- The project dialogue of the command line (`ProjectDialog`) still composes some checks itself (code repository:
  branches and open pull requests; rule repository: remote branches, clone or reuse). The manager needs the same
  checks without a console.
- The UI design is the artifact "YADE Fat Client – durchgängiges UI-Design"; this change builds the boards "Setup",
  "Settings" and "Komponente · Navigation" and the empty frame for the other pages.

## Goals / Non-Goals
**Goals:** the window with both areas, the setup assistant, settings, tray, installer and updates; everything later
phases need to only add pages (navigation entries, job registry, search provider, status sources).

**Non-Goals:** review, training, automation and reporting pages (phases 2–5); scheduled runs and polling; posting
comments; assistant skills; any change of command-line output.

## Decisions

### D1 Projects
```
Yade.Manager            WPF window, tray, Velopack, Program.cs      net10.0-windows, WinExe "YadeManager.exe"
   └─ Yade.Manager.Core view models, navigation, jobs, status      net10.0, references Yade.Application only
          └─ Yade.Application
```
`Yade.Manager.Tests` tests `Yade.Manager.Core` and runs on any OS. Alternative "one WPF project" rejected: view models
would only be testable on Windows, and the owner's managers already use the split.
`ArchitectureTests` gets the two new projects: references as in the spec; the existing check for infrastructure types
runs over `src/Yade.Manager*` too.

### D2 Shell and navigation
`MainViewModel` holds `Area` (Work, Reporting), the navigation entries of the design (`NavEntry`: key, label, badge,
page factory) and the current page per area, so switching areas returns to the page that was open. Pages of later
phases are `PlannedPageViewModel` with the text "Comes with <phase name>". Badges are empty in this phase.
Look: colours, spacing and type from the design canvas (accent `#3538CD`, status red `#D92D20`, yellow `#EAB308`,
green `#12B76A`, grey `#98A2B3`); font Segoe UI Variable like the MCP managers instead of Inter; light and dark theme
resources as in the MCP managers.

### D3 Setup assistant and settings on existing services
| Step | Services |
|---|---|
| Model source | `SetupService.CurrentModelSource`, `SetModelSource` |
| API key and endpoint | `SetupService.CurrentEndpoint`, `SetEndpoint`, `KeyState`, `StoreKey` |
| Model check | `SetupService.OpenForCheck`, `CheckModels`; `ModelService.SignInCopilot` (callback with page and code; the window shows the code and opens the page) |
| First project / Projects | `ProjectService` (D4), `RuleConfigFile` for gym models and default model, `ProjectService.Save`, `Sync`, `Remove` |
| Models and prices | `ModelService.Catalog`, model settings |
| Repository cache | `CacheService.List`, `Prune` |

Long steps (model check, clone, sync, prune) run as jobs (D6) so the window stays responsive.
"Models and prices" shows prices read-only with "Open settings file" in this phase; editing prices comes later.

### D4 Small additions to `Yade.Application`
The checks the project dialogue composes in the command line move into `ProjectService`, returning records:
- `CheckCodeRepository(url)` → default branch, branches, number of open pull requests or the reason they are not
  readable, sign-in used.
- `CheckRulesRepository(url)` → default branch, branches.
- `PrepareRulesFolder(url, branch, folder)` → cloned or reused, head commit.
- `LocalRulesFolder(folder)` → git work tree or not, branches, current branch.
`ProjectDialog` calls them and prints exactly what it printed before (`Yade.Cli.Tests` unchanged).

### D5 Tray
`Tray/TrayIcon.cs` and `Tray/TrayMenuWindow.xaml` copied in structure from the reference and adapted (name, glyph "Y",
tile `#3538CD`). The state comes from `ManagerStatus` in `Yade.Manager.Core` (testable): `Error` when no model source
works or no project exists, `Attention` reserved for later phases (findings or rules waiting), `Stopped` reserved for
paused automation (phase 4), else `Running`. Menu in this phase: header, one line per project, "Open manager",
"Start with Windows", "Exit".

### D6 Jobs
`JobRegistry` in `Yade.Manager.Core`: start, progress text, cancel, done; the job button in the header lists them.
Phase 1 jobs: model check, clone, sync, prune. The updater asks the registry before installing (spec "Jobs running").

### D7 Data and settings of the window
Same data as the command line through `YadeEnvironment.ForCurrentUser()` and its variables. Window state (last
project, last area and page, window size) in `%LOCALAPPDATA%\yade\manager.json`, written only by the manager. The
manager reloads `projects.json` and `models.json` when the window is activated, so changes made with the command line
appear without a restart; a save writes the whole file as the command line does (last writer wins, as between two
terminals today).

### D8 Packaging, updates, single instance
- `Program.cs` runs `VelopackApp.Build()` with hooks before WPF starts: after install and on first run set the
  HKCU Run entry `YadeManager.exe --tray`; before uninstall remove it. Package `Velopack` with the version the MCP
  managers use.
- `Updater` copied from the reference, repository `https://github.com/trosinde/yade`, prerelease channel when the
  installed version contains "-", check at start and every 6 hours, footer texts as in the spec; before installing
  it asks the `JobRegistry`.
- Single instance: named mutex per user plus a named pipe; a second start sends "show" and exits.
- Release (`release.yml`): after the command-line steps, publish `src/Yade.Manager` self-contained win-x64, sign
  `YadeManager.exe`, `vpk pack --packId YadeManager --packVersion <version> --mainExe YadeManager.exe` with the same
  certificate, copy setup and update files to the release assets, check the mandatory assets, then the existing SBOM,
  scan and checksums. `build/sbom.slnf` includes both manager projects.
- One tag, one version, both products. Velopack's `GithubSource` reads the release feed of the newest releases; since
  every release carries the manager files, the feed is always there. Verified in task 6.4 with two prereleases.

## Risks / Trade-offs
- [A release built without the manager would leave updaters without a feed] → the asset check fails the workflow
  when a manager file is missing.
- [Manager and command line write `projects.json` at the same moment] → last writer wins as today; the manager
  reloads on activation; acceptable for one user on one computer.
- [WPF code cannot be built on Linux runners] → `EnableWindowsTargeting` (already in `Directory.Build.props`) lets it
  compile; logic sits in `Yade.Manager.Core`, tested everywhere; CI is Windows.
- [Velopack and the self-contained single-file `yade.exe` in the same release confuse users] → release notes and the
  manual name both: "Command line: yade-<v>-win-x64.zip", "Manager: YadeManager-win-Setup.exe".

## Migration Plan
Nothing to migrate: the manager reads the existing data folder. Rollback: uninstall the manager in Windows settings;
the command line is unaffected.
