# manager-shell Specification

## Purpose

The YAAR Manager is the Windows window and tray of YAAR for setting up, training rules and reviewing pull requests,
with statistics in a reporting area of its own. It only shows and asks; all workflows come from the application layer.

## Requirements

### Requirement: Manager on the application layer
The manager SHALL reference only `Yaar.Application` (and its own projects) and SHALL NOT build infrastructure such as
git, the repository cache, HTTP clients, model gateways, the Copilot backend or Azure DevOps hosts.

#### Scenario: References checked
- **WHEN** the tests run
- **THEN** `Yaar.Manager.Core` references only `Yaar.Application`, `Yaar.Manager` only `Yaar.Manager.Core` and
  `Yaar.Application`, and no source file of either constructs an infrastructure type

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
- **WHEN** a project was added with `yaar projects add`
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
- **THEN** the assistant checks access, proposes the target branch, rule branch and the gym models from `yaar.json`,
  and saves the project only on "Save"

### Requirement: Settings
"Settings" SHALL offer "Projects" (list, add, edit, sync, remove), "Model sources and key" (source, endpoint, key set
or cleared, GitHub Copilot on or off and sign-in), "Models and prices" (available models with their price),
"Repository cache" (size per repository, prune), "Assistant" (OpenCode and skills) and "About and updates". The API key SHALL never be shown, only
whether it is stored or comes from the environment.

#### Scenario: Edit a project
- **WHEN** the user changes the rule branch of a project and clicks "Save"
- **THEN** the same checks as `yaar projects edit` run and the project is saved only when they pass

#### Scenario: Remove a project
- **WHEN** the user removes a project
- **THEN** the manager asks "Forget project '<name>'? Nothing in the repositories is deleted." and removes only the
  entry in `projects.json`

### Requirement: OpenCode check
The manager SHALL detect whether OpenCode is installed (OpenCode Desktop among the installed programs, or `opencode`
on the PATH) and whether the YAAR skills are in place, and show it in "Settings › Assistant". When OpenCode is missing,
"Download OpenCode Desktop" SHALL open https://opencode.ai/download in the browser; the manager SHALL NOT download or
install anything itself. The setup assistant SHALL show the same hint after "Save".

#### Scenario: OpenCode missing
- **WHEN** neither OpenCode Desktop nor `opencode` is found
- **THEN** "Settings › Assistant" shows "OpenCode not found – rules are improved in OpenCode." with the button
  "Download OpenCode Desktop", and the button opens the download page

#### Scenario: OpenCode installed
- **WHEN** OpenCode Desktop is installed and the skills are in place
- **THEN** "Settings › Assistant" shows "OpenCode Desktop found" and "YAAR skills installed (<n>)" without a button

### Requirement: Search
Ctrl+K SHALL open a search over the rules of the current project and the projects; Enter SHALL open the hit.

#### Scenario: Find a rule
- **WHEN** the user types "DEMO-001" or a word of its title
- **THEN** the rule is listed and Enter opens it under "Rules"

### Requirement: Tray icon
The manager SHALL show a tray icon following the owner's MCP tray standard: drawn in code as the check-Y (a "Y" whose
right arm runs out into a check mark), states `Running`, `Attention`, `Error` and `Stopped`, tooltip "YAAR – <status>"
of at most 63 characters. Closing the window SHALL keep the manager running in the tray; only "Exit" ends it.

#### Scenario: Error state
- **WHEN** no model source works or no project exists
- **THEN** the icon shows the check-Y with the red dot and the tooltip names the reason

#### Scenario: Stopped state
- **WHEN** the automation is paused
- **THEN** the icon shows the check-Y on a grey tile

#### Scenario: Close the window
- **WHEN** the user closes the manager window
- **THEN** the manager keeps running in the tray

### Requirement: Product icon
The check-Y SHALL be the icon of `YaarManager.exe`, `yaar.exe`, every manager window, the start menu shortcut, the
notifications and the setup; install and update SHALL make Explorer reload its icon cache.

#### Scenario: After an update
- **WHEN** an installed manager that showed the default icon updates to this version
- **THEN** start menu shortcut and taskbar button show the check-Y

### Requirement: Tray menu
Left or right click on the icon SHALL open the menu window, double click SHALL open the manager. The menu SHALL show
the product name with the status, one line per project, "Open manager", "Start with Windows" with a check mark and
"Exit".

#### Scenario: Open a project from the menu
- **WHEN** the user clicks the line of a project
- **THEN** the manager opens with that project chosen

### Requirement: Diagnostic log
The manager, the installer hooks and the command line SHALL write one text file per day, `yaar-<yyyy-MM-dd>.log` in
`%LOCALAPPDATA%\yaar\logs` (or `YAAR_LOGS`), kept 30 days. Each line SHALL carry time, level, component (`manager`,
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
changes, update checks and installs, unhandled errors, the installer steps, and each `yaar` command with duration and
exit code plus the last lines of output when it fails. "Settings › About and updates" SHALL show the folder and "Open
log folder".

#### Scenario: Failed job
- **WHEN** a manager job fails
- **THEN** the log of the day holds an ERROR line with the job name and duration followed by the exception and stack
  trace

#### Scenario: Failed command
- **WHEN** `yaar review` ends with exit code 1
- **THEN** the log holds the command, the exit code, the duration and the last lines of its output

### Requirement: Settings follow the setup assistant
The first five settings sections SHALL be the steps of the setup assistant with the same names, order and forms: "Model
source", "Models", "Project", "Gym models", "OpenCode". A section MAY show more than the step, below a line. Each of the five
SHALL show whether it is done or what is missing, in the side bar, in the section and in the assistant. A step SHALL lead to its
section and a section to its step, and typed values SHALL stay on the way.

#### Scenario: From the assistant to the details
- **WHEN** the user types an endpoint on "Model source" and clicks "More in Settings › Model source"
- **THEN** the section shows the same form with the typed endpoint, and below the line the key variable and "Clear key"

#### Scenario: Something is missing
- **WHEN** an endpoint is set and no API key is stored or set in the environment
- **THEN** "Model source" has a "!" in the side bar and says "No API key yet"

#### Scenario: Last model check
- **WHEN** a model check found models and the manager starts again
- **THEN** "Models" shows "✓" with the numbers of that check, until the model source changes

### Requirement: Setup assistant with five steps
When no model settings or no project exist, the manager SHALL open the setup assistant. It SHALL save each step with "Next", ask
for endpoint and key only when the model source needs them, and open "To do" with "Done". It SHALL NOT install assistant skills
or change the PATH. This replaces the four steps of the requirement "Setup assistant".

#### Scenario: Copilot only
- **WHEN** the user chooses "GitHub Copilot" as model source
- **THEN** endpoint and key are not shown and "Next" opens "Models"

#### Scenario: Project check fails
- **WHEN** the user clicks "Next" on "Project" and the rule folder does not exist
- **THEN** the step stays open, says what is wrong, and nothing is saved

#### Scenario: Gym models
- **WHEN** the project is saved
- **THEN** "Gym models" lists the models cheapest first with those of `yaar.json` ticked, and "Next" saves a changed choice

#### Scenario: Order of the steps
- **WHEN** no project exists
- **THEN** "Gym models" and "OpenCode" cannot be opened; the steps before them can

#### Scenario: Project unchanged
- **WHEN** the assistant is opened again with a project and the user clicks "Next" on "Project"
- **THEN** the next step opens without checking and saving the project again

### Requirement: Project section
Settings › Project SHALL show all projects and the form of the current one without a further click, and below it the rule
repository settings. Another form SHALL replace typed values only after a question. Saving the rule repository settings SHALL keep
the gym models, the default model and the minimum cases that are in `yaar.json` at that moment.

#### Scenario: Models changed meanwhile
- **WHEN** the project form is open, the gym models are changed elsewhere and the rule repository settings are saved
- **THEN** `yaar.json` keeps the new gym models

### Requirement: Areas of the window
The window SHALL have the areas "To do", "Review" (Open pull requests, Last run), "Train" (Rules, Gym, New rules), "Reporting" and
"Settings". An area SHALL open its last page, also after a restart, and the first time its first page. The manager SHALL start on the last
page of To do, Review or Train. Pages below a page, such as a rule or the findings of a pull request, SHALL keep area and entry marked.
This replaces the requirement "Two areas".

#### Scenario: Back to training
- **WHEN** the user was in the gym, opens Review and then clicks Train
- **THEN** the gym opens

#### Scenario: First time
- **WHEN** the user clicks Train for the first time
- **THEN** "Rules" opens

### Requirement: Numbers in the navigation
Review SHALL show the number of findings waiting for a decision, Train the number of rules waiting for their next step, To do the sum of
both; 0 SHALL show no number. The numbers SHALL come from what the pages read and SHALL NOT cause a request per click.

#### Scenario: Finding decided
- **WHEN** 7 findings wait and the user posts one
- **THEN** Review shows 6

#### Scenario: Other project
- **WHEN** the user chooses another project
- **THEN** the numbers of the project before disappear at once, also when one of its pages answers late

### Requirement: Areas can be left out
Areas and the blocks of "To do" SHALL come from one list. An area that is not visible there SHALL appear neither in the activity bar nor on
"To do", and its things SHALL NOT be counted.

#### Scenario: Every area visible
- **WHEN** nothing is hidden, as today
- **THEN** all five areas and both blocks of "To do" are shown

### Requirement: Controls of a table are never cut
In a window of 1280 px a table SHALL show check boxes, numbers and ages completely; long texts SHALL give way and show their full text in
a tooltip.

#### Scenario: Open pull requests
- **WHEN** the window is 1280 px wide
- **THEN** the check box of each pull request is shown completely and "12 days ago" stands in one line

### Requirement: Setup assistant without model access
"Model source" SHALL offer "None for now" besides endpoint, GitHub Copilot and both. With it "Next" SHALL go on without endpoint, key
or sign-in, "Models" and "Gym models" SHALL say "Needs model access" without being required, and the assistant SHALL not open again at
the next start because of it. This changes the requirement "Setup assistant with five steps".

#### Scenario: Finish without access
- **WHEN** the user chooses "None for now", adds a project and goes on to "Done"
- **THEN** "To do" opens, the tray icon is not red and its text ends with "no model access"

#### Scenario: Copilot without sign-in
- **WHEN** "GitHub Copilot" is chosen and the user does not sign in
- **THEN** the assistant goes on and the state is "Not signed in to GitHub Copilot", the same as without access

### Requirement: Reason for missing actions
Without model access Rules, Gym, Open pull requests and To do SHALL show the line "No model access: reviews and training are off."
with "Set up model access", which opens Settings › Model source. The line and the hidden actions SHALL follow a change of the
source, key or sign-in without a restart.

#### Scenario: Key stored
- **WHEN** the user stores an API key in the settings and goes back to Rules
- **THEN** the line is gone and the training buttons are shown

#### Scenario: Key refused
- **WHEN** a measurement fails because the endpoint refuses the key
- **THEN** the error is shown and the buttons stay
