# Tasks: add-manager-shell

## 1. Projects and layers
- [x] 1.1 Projects `Yade.Manager.Core` (net10.0, references `Yade.Application`), `Yade.Manager` (net10.0-windows, WPF, WinExe `YadeManager.exe`), `Yade.Manager.Tests`; in `Yade.slnx` and `build/sbom.slnf`; `Velopack` pinned in `Directory.Packages.props`. Verify: CI "Build and test (Windows)" green.
- [x] 1.2 `ArchitectureTests` extended: references of both manager projects and no infrastructure types in `src/Yade.Manager*`. Verify: `ArchitectureTests` green, and red on a deliberate `new HttpClient()` in a local try.

## 2. Application layer additions (D4)
- [x] 2.1 `ProjectService.CheckCodeRepository`, `CheckRulesRepository`, `PrepareRulesFolder`, `LocalRulesFolder` returning records. Verify: new tests in `ServiceTests` with a local bare repository and the fake Azure DevOps host.
- [x] 2.2 `ProjectDialog` uses them. Verify: `Yade.Cli.Tests` unchanged and green.
- [x] 2.3 `AssistantService.Detect` (OpenCode Desktop, `opencode` on PATH, YADE skills). Verify: `AssistantServiceTests` with a fake uninstall list, PATH and skills folder.

## 3. Shell
- [x] 3.1 `MainViewModel` with areas Work and Reporting, navigation entries and labels exactly as in the spec, page memory per area, `PlannedPageViewModel` ("Comes with <phase name>"). Verify: `NavigationTests` (switch area, return to last page, planned page text).
- [x] 3.2 Project picker from `projects.json`, reload on activation, last project in `manager.json`, branch mismatch message with "Copy command". Verify: `ProjectPickerTests` with a temporary projects file and a rule folder on another branch.
- [x] 3.3 Search Ctrl+K over rules of the current project and projects. Verify: `SearchTests` (id and title word find DEMO-001 in the demo rules).
- [x] 3.4 `JobRegistry` and job button. Verify: `JobRegistryTests` (start, progress, cancel, done).
- [ ] 3.5 WPF window, navigation, themes light and dark, footer, as in the design boards. Verify: manual check on Windows against the boards "Komponente · Navigation" and "Work · To do" (frame only), screenshots in the pull request.

## 4. Setup assistant and settings
- [x] 4.1 `SetupAssistantViewModel`: four steps, Copilot only skips "API key and endpoint", nothing stored before a step is confirmed, "Save" opens "To do". Verify: `SetupAssistantTests` with temporary data folder, fake endpoint and fake key store.
- [x] 4.2 Model check with Copilot sign-in callback (code shown, page opened) and OK/FAIL list. Verify: `SetupAssistantTests` with the fake endpoint (one model FAIL does not block "Next").
- [x] 4.3 First project and Settings › Projects (add, edit, sync, remove with the question in the spec) on `ProjectService`. Verify: `ProjectsPageTests` with a local bare rule repository.
- [ ] 4.4 Settings › Model sources and key (key never shown), Models and prices (read-only, "Open settings file"), Repository cache (list, prune), Assistant (OpenCode found or "Download OpenCode Desktop" opening https://opencode.ai/download, skills count; same hint after "Save" in the setup assistant), About. Verify: `SettingsTests`; manual check that the key field shows only "stored" or "from environment".

## 5. Tray, start and single instance
- [x] 5.1 `ManagerStatus` (Running, Error with reason; Attention and Stopped reserved). Verify: `ManagerStatusTests`.
- [ ] 5.2 `TrayIcon` and `TrayMenuWindow` after the tray standard (icon states, menu entries of this phase, tooltip ≤ 63 characters, close keeps running). Verify: manual check on Windows: four states forced in a debug build, menu light and dark, click, double click, Esc, focus loss.
- [ ] 5.3 Single instance (mutex and pipe) and "Start with Windows" (HKCU Run, `--tray`). Verify: manual check: second start brings the window to the front; after a Windows restart the manager is in the tray.

## 6. Installer, updates, release
- [x] 6.1 Package folder with `YadeManager.exe`, `yade.exe` and `skills/` (shared runtime, or single-file `yade.exe` as fallback; record which). Verify: release workflow on a prerelease tag; folder listing in the pull request.
- [ ] 6.2 `Program.cs` with Velopack hooks: PATH entry for the stable folder, skills copied, Run entry after install; all three removed before uninstall, data folder kept. Verify: `InstallHookTests` for the PATH and skills steps with temporary folders; manual check install and uninstall on a clean Windows user (new terminal finds `yade`, OpenCode lists the skills).
- [x] 6.3 `Updater` after the update standard (repository `trosinde/yade`, prerelease channel, start and every 6 h, footer texts, question, waits for manager jobs and running `yade.exe` of the installation). Verify: `UpdaterStateTests` (portable, up to date, available, declined, runs in progress).
- [x] 6.4 `release.yml`: zip steps unchanged; publish, sign both executables, `vpk pack`, mandatory asset check, SBOM with manager projects. Verify: workflow run on a prerelease tag lists all assets of the spec; zip content compared with the previous release.
- [x] 6.5 `yade setup` from the installation: skills reported as installed, no PATH question. Verify: `SetupCommandTests` case with the program folder already on the PATH (existing behaviour of the zip unchanged).
- [ ] 6.6 Update path. Verify (owner): install prerelease N, publish N+1, update through the footer while a `yade review` runs in a terminal (the manager waits), afterwards manager in the tray, `yade --version` shows N+1, skills refreshed.

## 7. Diagnostic log
- [x] 7.1 `DiagnosticLog` in `Yade.Application` (daily files, 30 days, masking, never throws), used by manager jobs, setup assistant, projects, settings, updates, unhandled errors, installer hooks and every `yade` command (`TailWriter` keeps the last output lines). "Open log folder" in About. Verify: `DiagnosticLogTests` (format, masking, retention, unwritable folder) and `UpdaterStateTests` (log folder command).

## 8. Docs
- [x] 8.1 Decisions 48 (manager = WPF window and tray on `Yade.Application`, replaces 20; one installer for manager, command line and skills, zip for pipelines, shared data folder) and 49 (areas Work and Reporting, click targets of the design), roadmap 11a–11e, concept section 6, manual chapters "Installation and setup" (setup for workstations, zip for pipelines) and "The manager" (first start, settings), README. Verify: review in the pull request; manual PDF builds in CI.

## 9. Code scanning
- [x] 9.1 CodeQL notes of pull request #52 fixed instead of only resolved: response helper in the test handler, `Select` in the OpenCode and program lookups (Windows-only part marked), summaries on the `DiagnosticLog` and `UpdateViewModel` constructors, `using` for the job, tray icon built as an in-memory .ico so no `DestroyIcon` call is needed. Verify: CodeQL check of the fix pull request shows no open note for these files; build and tests green; tray icon looks unchanged (manual Windows check).

## Verification notes
- Tests are grouped by topic: `ShellTests` (3.1–3.4, 5.1), `SetupAndSettingsTests` (4.1–4.4), `UpdaterStateTests` (6.3),
  `ManagerSupportTests` and `DiagnosticLogTests` (2.x, 7.1) in `Yade.Application.Tests`, `SetupCommandTests` (6.5).
- 4.1: "Save" in the last step shows the OpenCode hint (requirement "OpenCode check"); "Done" opens "To do".
- 6.1: decided for the fallback – `yade.exe` single file next to the self-contained manager (design D8), recorded in
  `release.yml`; the folder listing follows with the first prerelease.
- Open: 1.2 (deliberate red check), 4.2 (fake endpoint with one failing model), 4.4 (manual key field check) and all
  manual Windows checks (3.5, 5.2, 5.3, 6.1, 6.2, 6.4, 6.6) and the docs review (8.1).

Checked 2026-12-20 (change chore-openspec-cleanup): 1.2, 4.2, 6.1, 6.4 and 8.1 are in the code (ArchitectureTests, SetupAndSettingsTests, `release.yml` with `vpk pack` and the asset check, decisions 48 and 49); 4.4 and 6.2 are built too and wait only for their manual check; the manual checks are in `docs/plan/owner-checks.md`.
