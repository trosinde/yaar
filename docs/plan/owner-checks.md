# Owner checks and open tasks

Collected from the task lists of all OpenSpec changes on 2026-12-20 (change chore-openspec-cleanup), before they were archived.
A change is archived once its code is merged; what only the owner can check (on Windows, in the company network, with real
repositories) stays here instead of blocking the archive. Tick a line or delete it when it is done.

## Owner checks

| Change | Check | Status |
|---|---|---|
| `add-rule-format` | 4.2 Verify against real rules: the owner runs `yaar rules validate` on the rule repository locally; any | open |
| `add-repo-cache` | 4.2 The owner runs `yaar cache checkout` against a real repository locally (cache outside the repository). Verify: owner | open |
| `add-model-access` | 4.2 The owner runs `yaar models list` against the real endpoint locally. Verify: owner confirms the list matches | open |
| `add-gym-measure` | 5.1 The owner runs `yaar gym measure demo DEMO-001 --models <two real models>` against the real endpoint. | open |
| `add-gym-measure` | 5.2 The owner checks whether the real rule repository's `evaluation/expected-findings.md` fits design D1 and | open |
| `add-gym-release` | 5.1 The owner measures, classifies and releases one demo rule with real models locally. Verify: owner confirms | open |
| `add-local-review` | 4.1 The owner runs `docs/try-it.md` against a real project and real models. Verify: owner confirms each step | open |
| `add-release` | 2.1 The owner tags `v0.1.0-preview.1`, installs the zip, runs `yaar setup` and `docs/try-it.md`. Verify: owner | open |
| `add-guided-project-setup` | 5.1 The owner adds a real project with the dialogue. Verify: owner confirms (no project data is committed). | open |
| `add-setup-endpoint-check` | 2.1 The owner runs `yaar setup` against the real endpoint. Verify: owner confirms the model check. | open |
| `fix-incomplete-pull-requests` | 2.1 The owner runs `yaar projects edit` against the real server. Verify: owner confirms the URL is accepted. | open |
| `add-rules-table` | 2.1 The owner asks OpenCode for the active rules of a real project. Verify: owner sees the table unchanged. | open |
| `rules-table-default` | 2.1 The owner asks OpenCode for the rules of a real project. Verify: owner sees the table. | open |
| `add-version-details` | 2.1 The owner runs `yaar --version` after a local build. Verify: owner sees the commit of `git log -1`. | open |
| `default-model-in-dialog` | 2.1 The owner runs `yaar setup` and `yaar projects edit` with a set default model. Verify: owner sees and keeps it. | open |
| `add-gym-progress` | 2.1 The owner measures a real rule in OpenCode and runs two at once. Verify: owner sees progress lines and the status table. | open |
| `lean-fetch` | 2.1 The owner measures a rule with a pull request case on the large repository. Verify: no long wait at the start. | open |
| `add-gym-show` | 2.1 The owner asks OpenCode for the gym results of API-001. Verify: one table with cost per model. | open |
| `add-rule-improvement` | 2.1 The owner develops a rule on a real pull request in OpenCode. Verify: owner sees findings with marked lines and nothing posted. | open |
| `rename-rule-improvement` | 2.1 The owner runs `yaar setup`. Verify: OpenCode lists `yaar-improve`, not `yade-develop`. | open |
| `fix-release-status` | 2.1 The owner sets API-001 back to observe. Verify: done without measuring. | open |
| `add-copilot-provider` | 2.1 The owner switches Copilot on, lists the models and measures a rule with a `copilot/…` model. Verify: owner sees results and no permission other than read_file was granted. | open |
| `add-gym-ladder` | 2.1 The owner measures a real rule with three models. Verify: fewer calls than before, reason shown for skipped models. | open |
| `fix-copilot-sign-in` | 2.1 The owner runs `yaar setup` with source 2 before and after `copilot login`. Verify: first a plain message without stack trace, then the Copilot models are listed. | open |
| `add-user-manual` | 2.1 The owner reads the manual (HTML artifact of the pull request) and sets YAAR up on a second computer only with chapter 3. Verify: owner confirms. | open |
| `add-user-manual` | 2.2 The next release has `Yaar-Manual-<version>.pdf` as asset and in the zip. Verify: owner checks the release. | open |
| `fix-gym-transport-errors` | 2.1 The owner measures API-006 again. Verify: a failing connection shows `×` with its cause and "incomplete", not "gate 1 failed". | open |
| `add-copilot-sign-in` | 2.1 The owner runs `yaar setup` with source 2 on a computer without Copilot sign-in. Verify: code and page shown, after confirming the Copilot models are listed; a second setup does not ask again. | open |
| `fix-version-commit` | 2.1 The owner builds locally and runs `yaar --version`. Verify: it shows `0.0.0-dev+<commit>` with the commit of `git log -1`. | open |
| `fix-setup-keeps-endpoint` | 2.1 The owner adds the gateway URL again once (`yaar setup`, source 3), then switches 2 and back to 3. Verify: `yaar models list` shows the gateway models again without typing the URL. | open |
| `add-rule-usage-stats` | 5.1 The owner runs a few reviews, then `yaar stats collect --project <name>` from a scheduled task and `yaar stats show --project <name>`. Verify: records appear on `yaar-stats` of the rule repository, the rule branch is unchanged, the outbox is empty, the table lists every rule in review. | open |
| `change-endpoint-first` | 2.1 The owner runs the gym with both sources while the endpoint budget is used up. Verify: the runs are answered through Copilot instead of failing; with budget, the endpoint answers. | open |
| `add-gym-batch-skill` | 2.1 The owner asks OpenCode "work through the untested rules of <project>". Verify: one question at the start, the gym table after every rule, reason and help for each rule that did not pass, each passing rule released as observe with its model, the next rule without asking, one summary table at the end. | open |
| `change-rules-table-category` | 2.1 The owner runs `yaar rules list --project <name>` in OpenCode and in a console. Verify: one table, Category visible, fits a normal screen. | open |
| `fix-gym-models-preselect` | 2.1 The owner runs `yaar setup` (step 5) and `yaar projects edit <name>`. Verify: the gym models chosen before are marked; Enter keeps them. | open |
| `change-rules-table-level` | 2.1 The owner runs `yaar rules list --project <name>`. Verify: every rule shows its level next to the severity. | open |
| `add-review-batch-skill` | 2.1 The owner asks OpenCode "run the open pull requests of <project>, category code, released only". Verify: one | open |
| `add-gym-improve-skill` | 2.1 The owner asks OpenCode "DEMO-001 does not pass, improve it" on a rule that fails gate 1. Verify: overlap checked first, then "too specific" or "too general" with the run that shows it, a diff that is applied only after agreement, synthetic cases when the case is the problem, the view before and after, one line in `improvements.md`, nothing pushed or posted. | open |
| `change-overview-by-category` | 2.1 The owner asks OpenCode "run the open pull requests of <project>, category <name>". Verify: the output starts | open |
| `add-manager-shell` | 3.5 WPF window, navigation, themes light and dark, footer, as in the design boards. Verify: manual check on Windows against the boards "Komponente · Navigation" and "Work · To do" (frame only), screenshots in the pull request. | open |
| `add-manager-shell` | 4.4 Settings › Model sources and key (key never shown), Models and prices (read-only, "Open settings file"), Repository cache (list, prune), Assistant (OpenCode found or "Download OpenCode Desktop" opening https://opencode.ai/download, skills count; same hint after "Save" in the setup assistant), About. Verify: `SettingsTests`; manual check that the key field shows only "stored" or "from environment". | open |
| `add-manager-shell` | 5.2 `TrayIcon` and `TrayMenuWindow` after the tray standard (icon states, menu entries of this phase, tooltip ≤ 63 characters, close keeps running). Verify: manual check on Windows: four states forced in a debug build, menu light and dark, click, double click, Esc, focus loss. | open |
| `add-manager-shell` | 5.3 Single instance (mutex and pipe) and "Start with Windows" (HKCU Run, `--tray`). Verify: manual check: second start brings the window to the front; after a Windows restart the manager is in the tray. | open |
| `add-manager-shell` | 6.2 `Program.cs` with Velopack hooks: PATH entry for the stable folder, skills copied, Run entry after install; all three removed before uninstall, data folder kept. Verify: `InstallHookTests` for the PATH and skills steps with temporary folders; manual check install and uninstall on a clean Windows user (new terminal finds `yaar`, OpenCode lists the skills). | open |
| `add-manager-shell` | 6.6 Update path. Verify (owner): install prerelease N, publish N+1, update through the footer while a `yaar review` runs in a terminal (the manager waits), afterwards manager in the tray, `yaar --version` shows N+1, skills refreshed. | open |
| `add-manager-train` | 4.1 WPF pages Rules, Rule detail with release panel, Gym. Verify: CI build; manual check on Windows against the boards "Work · Train · Rules", "Rule detail", "Gym". | open |
| `add-manager-review` | 2.3 WPF pages and keys P/F/S/K. Verify: CI build; manual check on Windows against the boards. | open |
| `add-manager-progress` | 2.4 WPF: jobs list popup from the sidebar, step on the run page. Verify: CI build; manual check on Windows. | open |
| `add-manager-automation` | 2.4 WPF: task scheduler, notifications, `--run-scheduled`, pipe message, minute timer, settings views. Verify: CI build; manual check on Windows. | open |
| `add-manager-progress-ring` | 2.3 WPF ring control, header with fade and click, bars in the jobs list and pages (D3). Verify: CI build; manual check on Windows. | open |
| `add-manager-reporting` | 2.2 WPF views as the design boards. Verify: CI build; manual check on Windows. | open |
| `change-docs-manager-first` | 2.4 The owner reads the manual (PDF of the next release) and sets YAAR up from chapter 3 alone. Verify: owner confirms. | open |
| `polish-manager-first-use` | 1.8 Examples missing for the owner's rules although the cases exist: check his `expected-findings.md` against the parser (cases with code). Verify: owner runs "Update wiki"; the message names rules without examples and why. | open |
| `polish-manager-first-use` | 4.2 Cached pages and paging, decided from the perf lines. Waits for the owner's log lines "perf" (4.1); nothing is decided without them. | open |
| `change-docs-automation` | 3.1 The first run on `main` stopped with "GitHub Actions is not permitted to create or approve pull requests"; the pictures came by hand (#72). The owner allowed it: change-actions-create-prs, applied with `/setup-repository`. Verify: the next merge of a manager change brings a merged screenshot pull request. | open |
| `change-actions-create-prs` | 1.3 Owner runs `/setup-repository` (local, `gh` with admin rights). Verify: `build/Test-RepositorySetup.ps1` passes, and the next merge of a manager change brings a screenshot pull request that the workflow merges itself. | open |
| `add-direct-push` | 5.1 The owner reviews a pull request in the manager. Verify: the record is on `yaar-stats` within a minute, | open |
| `add-direct-push` | 5.2 The owner measures a rule. Verify: a pull request `yaar-gym/…` is opened and completes by itself, or the gym | open |
| `restyle-manager-night-ops` | 6.2 Owner checks the window on Windows against the canvas. Verify: manual check. | open |
| `polish-manager-second-test` | 1.7 Owner looks at drop-downs, tabs, date picker, title bar and the model check on his computer. Verify: owner confirms. | open |
| `polish-manager-second-test` | 3.4 Owner compares the first opening of Costs with before. Verify: log line "perf · CostsPageViewModel". | open |
| `align-settings-with-setup` | 2.5 Owner goes through the assistant and the settings on his computer, including the branch drop-downs (D6, no test without a window). Verify: owner confirms. | open |
| `show-wiki-link-in-findings` | 1.5 Owner opens a finding on his Azure DevOps Server: the button opens the right wiki page. Verify: owner confirms. | open |
| `explain-false-positives` | 1.5 Owner marks a finding wrong on his server: the file arrives on the rule branch. Verify: owner confirms. | open |
| `lighten-to-anthracite` | 1.3 Owner looks at it on his screen. Verify: owner confirms. | open |
| `raise-contrast-on-anthracite` | 1.4 Owner looks at it on his screen. Verify: owner confirms. | open |
| `fix-screenshots-merge` | 1.2 Without the secret. Verify: the run after this merge ends green with the warning "Screenshots wait for the owner". | open |
| `fix-screenshots-merge` | 1.3 Owner: create the token and store it as `SCREENSHOTS_TOKEN`. Verify: the next manager change brings a merged | open |
| `spike-opencode-server` | 4.2 Decision in `docs/decisions.md` with the next free number, confirmed by the owner. Verify: owner's yes. | open |
| `add-opencode-settings` | 1.7 Owner, on Windows: "Open OpenCode" opens OpenCode Desktop in the rule folder with the prompt. Verify: by hand, with Desktop | open |
| `change-navigation-areas` | 2.4 Owner checks the window against the boards, at 960 × 600 and at 100 %, 125 % and 150 % scaling (D5). Verify: owner confirms. | open |
| `change-finding-code-reference` | 1.8 Owner: measure all rules again with real models and compare the findings of a pull request with those before. | open |
| `add-web-client` | 3.3 Owner runs `docker compose up -d --build` on his computer and goes through the acceptance of the concept (phase 1). Verify: owner confirms. | open |
| `add-web-review` | 3.2 Owner reviews a real pull request of his project in the company network. Verify: owner confirms. | open |
| `add-web-gym` | 3.2 Owner measures and releases a rule of his project in the browser. Verify: owner confirms. | open |
| `add-web-webhook` | 1.3 Owner sets up the service hook on Azure DevOps Server and opens a pull request. Verify: owner confirms a review ran without a click. | open |
| `add-shared-triage` | 1.11 Owner: two people go through the findings of one real pull request; check that the decisions of one show on the | open |
| `add-settings-transfer` | 5.2 Owner: export with key, import for a second Windows user; export without key; file of the day before; wrong password. Verify: owner confirms. | open |
| `change-model-access-optional` | 5.3 Owner: new Windows user, setup with "None for now", look at rules and reports, store a key, measure. Verify: owner confirms. | open |
| `show-ready-for-released` | 2.1 Owner: the rules marked ready in Rule effectiveness are marked on To do, Rules, Gym and the rule. Verify: owner confirms. | open |
| `add-report-fixed-before-merge` | 2.1 Owner: after reviews of open pull requests and their merge, the quality report shows a number with its base. Verify: owner confirms. | open |
| `add-report-cli` | 2.1 Owner: `yaar report quality --project <own project>` gives the same numbers as the manager for the same period. Verify: owner confirms. | open |
| `add-report-period-compare` | 2.1 Owner: compares two quarters of an own project. Verify: owner confirms. | open |
| `add-report-grouping` | 2.1 Owner: sets up the teams of an own project and groups the quality report by team. Verify: owner confirms. | open |
| `keep-page-on-return` | 1.3 A pressed mouse selects no further rows (implemented, check open). Verify: by hand on Windows – press a row, move over others, only the first is chosen. | open |
| `rename-to-yaar` | 4.1 The owner updates an installed YADE from the next release. Verify: projects, key, reviews, autostart and scheduled run are there; `yaar --version` works in a new terminal. | open |
| `rename-to-yaar` | 4.2 The owner uninstalls YAAR on a test computer. Verify: `%LOCALAPPDATA%\yaar` is still there. | open |

## Open tasks that are not owner checks

Checked against the code on 2026-12-20; what is still open is listed with the reason.

| Change | Task | Status |
|---|---|---|
| `add-manager-shell` | 1.2 `ArchitectureTests` extended: references of both manager projects and no infrastructure types in `src/Yaar.Manager*`. Verify: `ArchitectureTests` green, and red on a deliberate `new HttpClient()` in a local try. | done – checked in the code on 2026-12-20 (ArchitectureTests, SetupAndSettingsTests, release.yml with vpk, decisions 48/49) |
| `add-manager-shell` | 4.2 Model check with Copilot sign-in callback (code shown, page opened) and OK/FAIL list. Verify: `SetupAssistantTests` with the fake endpoint (one model FAIL does not block "Next"). | done – checked in the code on 2026-12-20 (ArchitectureTests, SetupAndSettingsTests, release.yml with vpk, decisions 48/49) |
| `add-manager-shell` | 6.1 Package folder with `YaarManager.exe`, `yaar.exe` and `skills/` (shared runtime, or single-file `yaar.exe` as fallback; record which). Verify: release workflow on a prerelease tag; folder listing in the pull request. | done – checked in the code on 2026-12-20 (ArchitectureTests, SetupAndSettingsTests, release.yml with vpk, decisions 48/49) |
| `add-manager-shell` | 6.4 `release.yml`: zip steps unchanged; publish, sign both executables, `vpk pack`, mandatory asset check, SBOM with manager projects. Verify: workflow run on a prerelease tag lists all assets of the spec; zip content compared with the previous release. | done – checked in the code on 2026-12-20 (ArchitectureTests, SetupAndSettingsTests, release.yml with vpk, decisions 48/49) |
| `add-manager-shell` | 8.1 Decisions 48 (manager = WPF window and tray on `Yaar.Application`, replaces 20; one installer for manager, command line and skills, zip for pipelines, shared data folder) and 49 (areas Work and Reporting, click targets of the design), roadmap 11a–11e, concept section 6, manual chapters "Installation and setup" (setup for workstations, zip for pipelines) and "The manager" (first start, settings), README. Verify: review in the pull request; manual PDF builds in CI. | done – checked in the code on 2026-12-20 (ArchitectureTests, SetupAndSettingsTests, release.yml with vpk, decisions 48/49) |
| `spike-opencode-server` | 1.1 Version of terminal and Desktop. Verify: question 1 in the report has both. | open – the spike is not archived, it runs on the owner's computer |
| `spike-opencode-server` | 1.2 Try the links `open-project` and `new-session` from the report with Desktop closed and open. Verify: question 8 answered, one | open – the spike is not archived, it runs on the owner's computer |
| `spike-opencode-server` | 1.3 Compare with "Open OpenCode" in Settings › OpenCode (`add-opencode-settings`). Verify: the entry of "Open with" that works is named in | open – the spike is not archived, it runs on the owner's computer |
| `spike-opencode-server` | 2.1 `spikes/opencode-server/`, command `info`, for the background service (A) and for an own `opencode serve` (B). Verify: prints version | open – the spike is not archived, it runs on the owner's computer |
| `spike-opencode-server` | 2.2 Where the password of the service comes from, without printing it. Verify: question 3 answered; output and log searched for it. | open – the spike is not archived, it runs on the owner's computer |
| `spike-opencode-server` | 3.1 Copy `demo/` to a temporary folder, make one rule fail gate 1. Verify: `yaar gym show` says "gate 1 failed". | open – the spike is not archived, it runs on the owner's computer |
| `spike-opencode-server` | 3.2 `ask`: session in that folder, prompt "Use the skill yaar-gym-improve for rule DEMO-001 in project …", events printed live. | open – the spike is not archived, it runs on the owner's computer |
| `spike-opencode-server` | 3.3 `permission`: a question of OpenCode is shown and answered from the program, once with yes and once with no. Verify: after no | open – the spike is not archived, it runs on the owner's computer |
| `spike-opencode-server` | 3.4 `stop` and `reconnect`. Verify: stopping ends the work; after a lost connection the state is read again without doubles. | open – the spike is not archived, it runs on the owner's computer |
| `spike-opencode-server` | 4.1 Answer all questions in `docs/spikes/opencode-server.md`, with go or no-go (D4) and A or B (D1). Verify: no cell says "open". | open – the spike is not archived, it runs on the owner's computer |
| `spike-opencode-server` | 4.3 After a go: propose `add-opencode-server-settings` first, then `add-gym-assistant`. Verify: `openspec validate --all --strict`. | open – the spike is not archived, it runs on the owner's computer |
| `fix-jobs-test-timeout` | 1.2 Release again. Verify: the release workflow of the next tag passes its test step. | open – look at the test step of the next release |
| `change-finding-code-reference` | 1.7 Picture `finding.png` shows the line in the comment. Verify: picture after the merge. | open – look at the picture rendered by the workflow "Screenshots" |
| `add-shared-triage` | 1.10 Picture `finding.png` with a decision of someone else. Verify: picture after the merge. | open – look at the picture rendered by the workflow "Screenshots" |
