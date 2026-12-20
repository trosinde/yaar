# Design: add-manager-shell

## Context
- Layers since decision 43: `Yaar.Core`, `Yaar.Application` (services return records, report progress as events,
  never ask), clients only for input and output. `Yaar.Cli` is the only client today.
- The owner's MCP managers (reference: `trosinde/polarion-mcp`) are WPF apps split into `<Product>.Manager`
  (window, tray, Velopack, Windows only) and `<Product>.Manager.Core` (view models, MVVM helpers, services; plain
  `net10.0`), with tray and updates following the project documents "Tray-Standard der MCP-Familie" and
  "Update-Standard der MCP-Familie".
- The project dialogue of the command line (`ProjectDialog`) still composes some checks itself (code repository:
  branches and open pull requests; rule repository: remote branches, clone or reuse). The manager needs the same
  checks without a console.
- The UI design is the artifact "YAAR Fat Client – durchgängiges UI-Design"; this change builds the boards "Setup",
  "Settings" and "Komponente · Navigation" and the empty frame for the other pages.

## Goals / Non-Goals
**Goals:** the window with both areas, the setup assistant, settings, tray, one installer for manager, command line
and skills, and updates; everything later
phases need to only add pages (navigation entries, job registry, search provider, status sources).

**Non-Goals:** review, training, automation and reporting pages (phases 2–5); scheduled runs and polling; posting
comments; changes to the skills themselves; any change of command-line output.

## Decisions

### D1 Projects
```
Yaar.Manager            WPF window, tray, Velopack, Program.cs      net10.0-windows, WinExe "YaarManager.exe"
   └─ Yaar.Manager.Core view models, navigation, jobs, status      net10.0, references Yaar.Application only
          └─ Yaar.Application
```
`Yaar.Manager.Tests` tests `Yaar.Manager.Core` and runs on any OS. Alternative "one WPF project" rejected: view models
would only be testable on Windows, and the owner's managers already use the split.
`ArchitectureTests` gets the two new projects: references as in the spec; the existing check for infrastructure types
runs over `src/Yaar.Manager*` too.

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

### D4 Small additions to `Yaar.Application`
`AssistantService.Detect()` (new, Windows-guarded): OpenCode Desktop from the uninstall entries (HKCU and HKLM,
display name starting with "OpenCode"), `opencode` / `opencode.exe` on the PATH, YAAR skills in the default skills
folder. Returns a record; the manager only shows it and opens https://opencode.ai/download (the official download
page) with the shell. Alternative "download and run the installer": rejected, the user installs third-party software
himself.

The checks the project dialogue composes in the command line move into `ProjectService`, returning records:
- `CheckCodeRepository(url)` → default branch, branches, number of open pull requests or the reason they are not
  readable, sign-in used.
- `CheckRulesRepository(url)` → default branch, branches.
- `PrepareRulesFolder(url, branch, folder)` → cloned or reused, head commit.
- `LocalRulesFolder(folder)` → git work tree or not, branches, current branch.
`ProjectDialog` calls them and prints exactly what it printed before (`Yaar.Cli.Tests` unchanged).

### D5 Tray
`Tray/TrayIcon.cs` and `Tray/TrayMenuWindow.xaml` copied in structure from the reference and adapted (name, glyph "Y",
tile `#3538CD`). The state comes from `ManagerStatus` in `Yaar.Manager.Core` (testable): `Error` when no model source
works or no project exists, `Attention` reserved for later phases (findings or rules waiting), `Stopped` reserved for
paused automation (phase 4), else `Running`. Menu in this phase: header, one line per project, "Open manager",
"Start with Windows", "Exit".

### D6 Jobs
`JobRegistry` in `Yaar.Manager.Core`: start, progress text, cancel, done; the job button in the header lists them.
Phase 1 jobs: model check, clone, sync, prune. The updater asks the registry before installing (spec "Jobs running").

### D7 Data and settings of the window
Same data as the command line through `YaarEnvironment.ForCurrentUser()` and its variables. Window state (last
project, last area and page, window size) in `%LOCALAPPDATA%\yaar\manager.json`, written only by the manager. The
manager reloads `projects.json` and `models.json` when the window is activated, so changes made with the command line
appear without a restart; a save writes the whole file as the command line does (last writer wins, as between two
terminals today).

### D8 One installer, updates, single instance
- One Velopack package `Yaar` (`vpk pack --packId Yaar --mainExe YaarManager.exe`), setup `Yaar-win-Setup.exe`,
  default channel `win`. The package folder holds `YaarManager.exe`, `yaar.exe` and `skills/`. Owner decision
  18.12.2026: one installer, because "Improve in OpenCode" needs the skills and `yaar` of the same version next to the
  manager; separate setups could drift apart.
- Publish both self-contained win-x64 into one folder so they share the runtime files (the manager first, then the
  command line as a framework-dependent apphost on the same runtime). If that does not build cleanly, `yaar.exe` stays
  the single file of today next to the manager (bigger package, same behaviour); the task records which way was taken.
- `Program.cs` of the manager runs `VelopackApp.Build()` with hooks before WPF starts:
  - after install and after update: add the stable folder `%LOCALAPPDATA%\Yaar\current` to the user PATH (once),
    copy the skills with `SetupService.InstallSkills` to the default skills folder, set the HKCU Run entry
    `YaarManager.exe --tray` (after install only);
  - before uninstall: remove the PATH entry, the Run entry and the YAAR skills; the data folder stays.
- `Updater` copied from the reference, repository `https://github.com/trosinde/yaar`, prerelease channel when the
  installed version contains "-", check at start and every 6 hours, footer texts as in the spec. Before installing it
  asks the `JobRegistry` and looks for running `yaar.exe` processes from the installation folder, because Velopack ends
  every process in that folder when it swaps the files.
- Single instance: named mutex per user plus a named pipe; a second start sends "show" and exits.
- Release (`release.yml`): the existing zip steps stay; then publish into the package folder, sign `YaarManager.exe` and
  `yaar.exe`, `vpk pack` with the same certificate, copy setup and update files to the release assets, check the
  mandatory assets, then the existing SBOM, scan and checksums. `build/sbom.slnf` includes both manager projects.
- `yaar setup` from the installer: step "Skills" reports them as installed and step "PATH" finds the folder already on
  the PATH, so no question is asked; the zip keeps today's behaviour.

## Risks / Trade-offs
- [Velopack ends a running `yaar.exe` (for example a review started from OpenCode) when it swaps the files] → the
  manager asks before the update and waits until those runs ended.
- [The user also has the zip on the PATH] → two `yaar` on the PATH; `yaar --version` shows the path of the running
  copy; the manual says to remove the zip folder from the PATH after installing the setup.
- [Manager and command line write `projects.json` at the same moment] → last writer wins as today; the manager
  reloads on activation; acceptable for one user on one computer.
- [WPF code cannot be built on Linux runners] → `EnableWindowsTargeting` (already in `Directory.Build.props`) lets it
  compile; logic sits in `Yaar.Manager.Core`, tested everywhere; CI is Windows.
- [Setup and zip in the same release confuse users] → release notes and the manual: "Workstation:
  Yaar-win-Setup.exe", "Pipeline or portable: yaar-<v>-win-x64.zip".

## Migration Plan
Nothing to migrate: the installed copy reads the existing data folder. Users of the zip install the setup and remove
the zip folder from their PATH. Rollback: uninstall YAAR in the Windows settings; the data folder stays and the zip
works as before.
