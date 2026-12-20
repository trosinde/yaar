## Purpose
The YADE Manager is the Windows window and tray of YADE for setting up, training rules and reviewing pull requests,
with statistics in a reporting area of its own. It only shows and asks; all workflows come from the application layer.

## ADDED Requirements

### Requirement: Manager on the application layer
The manager SHALL reference only `Yade.Application` (and its own projects) and SHALL NOT build infrastructure such as
git, the repository cache, HTTP clients, model gateways, the Copilot backend or Azure DevOps hosts.

#### Scenario: References checked
- **WHEN** the tests run
- **THEN** `Yade.Manager.Core` references only `Yade.Application`, `Yade.Manager` only `Yade.Manager.Core` and
  `Yade.Application`, and no source file of either constructs an infrastructure type

### Requirement: Two areas
The window SHALL have two areas, switched at the top of the navigation with "Work" and "Reporting". "Work" SHALL list
"To do", the group "Review" with "Open pull requests" and "Last run", the group "Train" with "Rules", "Gym" and
"New rules", and "Settings". "Reporting" SHALL list "Quality report", "Rule effectiveness" and "Review coverage".
Statistics SHALL NOT appear in "Work" except as one card on "To do" that opens "Reporting".

#### Scenario: Switch area
- **WHEN** the user clicks "Reporting"
- **THEN** the navigation shows only the reporting entries and opens "Quality report"; "Work" brings back the work
  entries and the page that was open there

#### Scenario: Page of a later phase
- **WHEN** the user opens an entry whose page is not built yet
- **THEN** the page names what it will do and "Comes with <phase name>", and the rest of the window keeps working

### Requirement: Project picker
The navigation SHALL show the current project with its code repository, target branch and rule branch, and SHALL let
the user switch between the projects of `projects.json`. The choice SHALL be kept for the next start.

#### Scenario: Project from the command line
- **WHEN** a project was added with `yade projects add`
- **THEN** it is listed in the picker without further setup

#### Scenario: Rule folder on another branch
- **WHEN** the rule folder of the chosen project is on another branch than the project expects
- **THEN** the window shows "Rule folder is on '<branch>', project expects '<branch>': git checkout <branch>" with the
  button "Copy command", and the manager never switches the branch itself (as the command line)

### Requirement: Setup assistant
When no model settings or no project exist, the manager SHALL open a setup assistant with four steps: "Model source",
"API key and endpoint", "Model check", "First project". It SHALL store nothing before a step is confirmed, keep values
already set as defaults, skip "API key and endpoint" when only GitHub Copilot is chosen, and open "To do" after
"Save". It SHALL NOT install assistant skills or change the PATH.

#### Scenario: Copilot only
- **WHEN** the user chooses "GitHub Copilot" as model source
- **THEN** the assistant goes from "Model source" directly to "Model check"

#### Scenario: Copilot sign-in
- **WHEN** nobody is signed in to GitHub Copilot on this computer during "Model check"
- **THEN** the assistant shows the code and opens the sign-in page, waits for the confirmation and then shows
  "Signed in to GitHub Copilot as <name>"

#### Scenario: Model check
- **WHEN** "Model check" runs with an endpoint
- **THEN** every endpoint model is listed with "OK" or "FAIL" and the reason, Copilot models are listed as "listed"
  without a test call, and a "FAIL" does not block "Next"

#### Scenario: First project
- **WHEN** the user enters a project name, the code repository URL and the rule repository
- **THEN** the assistant checks access, proposes the target branch, rule branch and the gym models from `yade.json`,
  and saves the project only on "Save"

### Requirement: Settings
"Settings" SHALL offer "Projects" (list, add, edit, sync, remove), "Model sources and key" (source, endpoint, key set
or cleared, GitHub Copilot on or off and sign-in), "Models and prices" (available models with their price),
"Repository cache" (size per repository, prune), "Assistant" (OpenCode and skills) and "About and updates". The API key SHALL never be shown, only
whether it is stored or comes from the environment.

#### Scenario: Edit a project
- **WHEN** the user changes the rule branch of a project and clicks "Save"
- **THEN** the same checks as `yade projects edit` run and the project is saved only when they pass

#### Scenario: Remove a project
- **WHEN** the user removes a project
- **THEN** the manager asks "Forget project '<name>'? Nothing in the repositories is deleted." and removes only the
  entry in `projects.json`

### Requirement: OpenCode check
The manager SHALL detect whether OpenCode is installed (OpenCode Desktop among the installed programs, or `opencode`
on the PATH) and whether the YADE skills are in place, and show it in "Settings › Assistant". When OpenCode is missing,
"Download OpenCode Desktop" SHALL open https://opencode.ai/download in the browser; the manager SHALL NOT download or
install anything itself. The setup assistant SHALL show the same hint after "Save".

#### Scenario: OpenCode missing
- **WHEN** neither OpenCode Desktop nor `opencode` is found
- **THEN** "Settings › Assistant" shows "OpenCode not found – rules are improved in OpenCode." with the button
  "Download OpenCode Desktop", and the button opens the download page

#### Scenario: OpenCode installed
- **WHEN** OpenCode Desktop is installed and the skills are in place
- **THEN** "Settings › Assistant" shows "OpenCode Desktop found" and "YADE skills installed (<n>)" without a button

### Requirement: Search
Ctrl+K SHALL open a search over the rules of the current project and the projects; Enter SHALL open the hit.

#### Scenario: Find a rule
- **WHEN** the user types "DEMO-001" or a word of its title
- **THEN** the rule is listed and Enter opens it under "Rules"

### Requirement: Tray icon
The manager SHALL show a tray icon following the owner's MCP tray standard: drawn in code with the tile colour
`#3538CD`, states `Running`, `Attention`, `Error` and `Stopped`, tooltip "YADE – <status>" of at most 63 characters.
Closing the window SHALL keep the manager running in the tray; only "Exit" ends it.

#### Scenario: Error state
- **WHEN** no model source works or no project exists
- **THEN** the icon shows the red dot and the tooltip names the reason

#### Scenario: Close the window
- **WHEN** the user closes the manager window
- **THEN** the manager keeps running in the tray

### Requirement: Tray menu
Left or right click on the icon SHALL open the menu window, double click SHALL open the manager. The menu SHALL show
the product name with the status, one line per project, "Open manager", "Start with Windows" with a check mark and
"Exit".

#### Scenario: Open a project from the menu
- **WHEN** the user clicks the line of a project
- **THEN** the manager opens with that project chosen

### Requirement: Diagnostic log
The manager, the installer hooks and the command line SHALL write one text file per day, `yade-<yyyy-MM-dd>.log` in
`%LOCALAPPDATA%\yade\logs` (or `YADE_LOGS`), kept 30 days. Each line SHALL carry time, level, component (`manager`,
`cli`, `install`) with process id, source and message; errors SHALL add the full exception with stack trace. Keys,
tokens, passwords and credentials in URLs SHALL be masked; a failure to write SHALL never stop the work.

#### Scenario: Secret in a message
- **WHEN** a message contains `api_key=<value>` or `Bearer <token>`
- **THEN** the log shows `api_key=***` or `Bearer ***`

#### Scenario: Log folder not writable
- **WHEN** the log folder cannot be created
- **THEN** the work goes on without a log line and without an error

### Requirement: What the diagnostic log records
The log SHALL record every manager job with duration and result, failed checks of the setup assistant, project
changes, update checks and installs, unhandled errors, the installer steps, and each `yade` command with duration and
exit code plus the last lines of output when it fails. "Settings › About and updates" SHALL show the folder and "Open
log folder".

#### Scenario: Failed job
- **WHEN** a manager job fails
- **THEN** the log of the day holds an ERROR line with the job name and duration followed by the exception and stack
  trace

#### Scenario: Failed command
- **WHEN** `yade review` ends with exit code 1
- **THEN** the log holds the command, the exit code, the duration and the last lines of its output
