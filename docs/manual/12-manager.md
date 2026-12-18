# The YADE Manager

The YADE Manager is the window and tray icon that the setup `Yade-win-Setup.exe` installs (see
[Installation and setup](03-installation.md#with-the-setup)). It works on the same files as the command line: what you
set up in one is there in the other.

This version holds the frame, the setup assistant, the settings and **training** (rules, gym, release). Reviews and
reports follow in the next versions; their pages already show what they will do and when they come.

Long work never blocks the window: pages that read many files show a wait indicator ("Reading rules …"), and a thin bar
over every page shows that jobs run (measurements, syncs, releases). Closing the window keeps them running; "Exit"
asks while jobs run.

## First start

Without a model source or a project the manager opens its **setup assistant**:

1. **Model source** – GitHub Copilot (your own license), an API key with a model endpoint, or both.
2. **API key and endpoint** – only with an endpoint. The key is stored encrypted and never shown again.
3. **Model check** – lists the models and sends each endpoint model a tiny test question. With GitHub Copilot and
   nobody signed in, "Sign in to GitHub Copilot" shows a code; enter it on the page that opens.
4. **First project** – code repository and target branch, rule repository (URL) or a local rule folder, rule branch.
   "Check" next to each field reads branches and open pull requests; "Save" runs the same checks as
   `yade projects add`. Afterwards the manager shows whether it found OpenCode and the YADE skills.

"Setup assistant" at the bottom of the navigation opens it again at any time.

## The window

- **Work | Reporting** at the top switches the area. Each area remembers its last page, also after a restart.
- **Project** – the project you work on. When the rule folder is on another branch than the project expects, the
  manager says so and offers "Copy command" with the `git checkout`; it never switches the branch itself.
- **Search** (Ctrl+K) – rules of the current project by id or a word of the title, and projects by name. Enter opens
  the first hit.
- Bottom left: running jobs, the version with the update state, "Setup assistant".

Closing the window keeps the manager running in the tray. Click the tray icon for the menu (status, projects, "Open
manager", "Start with Windows", "Exit"); double-click opens the window. A red dot on the icon means: no model source or
no project.

## Train rules

**Rules** lists the rules of the project as `yade rules list` does, with filters (all, in review, next step open;
category, status, level). Above the table: the branch and commit of the rule folder, new commits on the server, local
commits not pushed, and the errors. Each row has at most one button for the next step:

| Button | When | What it does |
|---|---|---|
| Add cases | a bad or a good case is missing | opens OpenCode in the rule folder; the prompt is on the clipboard |
| Measure | cases complete, never measured | starts the measurement in the gym |
| Improve | measured, no model passed gate 1 | opens OpenCode with the prompt for the skill `yade-gym-improve` |
| Release | draft with a passing model, or observe | opens the release panel |

"Measure untested" measures all rules with cases and no measurement after one question that names the rules and the
most model calls.

**Rule detail** (click the id): status ladder, the rule's sections, the rule text, test cases, measurements with the
newest as a table, examples and wiki, and the history of the rule file. "Release as observe" / "Release as released"
opens the release panel: "Propose level and severity" asks the model once, you can change both, "Release and commit"
runs the same checks as `yade gym release`, and "Push the rule repository afterwards" pushes the rule branch (never
forced). A released rule can always be demoted to observe.

**Gym** shows the measurements running and of the last day, and one measurement live: one box per run (■ did what it
should, □ not or not yet, × not run), progress, remaining time and "Stop". At the end it says what to do next:
"Release as observe" when a model passed, "Improve in OpenCode" when none did, "Measure again" when runs could not
reach the model. The result file is written into the rule repository as on the command line.

**OpenCode**: with OpenCode Desktop the manager opens the rule folder as a project; with only the command line it starts
`opencode` in a console in that folder. The prompt is always on the clipboard – paste it into OpenCode. If the folder
does not open (the project link of OpenCode Desktop is new), open the folder named in the message yourself.

## Settings

| Section | What you do there |
|---|---|
| Projects | add, edit, sync the rule folder, remove (only the entry; nothing in the repositories is deleted) |
| Model sources and key | model source, endpoint, store or clear the key, sign in to GitHub Copilot |
| Models and prices | all models of your sources with their price per million tokens |
| Repository cache | size per repository, prune (older than 7 days, over 10 GB) |
| Assistant | whether OpenCode and the YADE skills are found; "Download OpenCode Desktop" when not |
| About and updates | version, check and install updates, prereleases, the diagnostic log |

## Updates

The manager looks for a new version at start and every six hours, and asks before it installs. While a job of the
manager or a `yade` command of this installation is still running, it offers to wait until they are done. An update
brings the manager, `yade` and the skills together; restart OpenCode afterwards.

## Diagnostic log

Manager, installer and command line write to one log file per day:

```text
%LOCALAPPDATA%\yade\logs\yade-2026-12-18.log
```

Each line holds time, level, who wrote it (`manager`, `cli`, `install`) and what happened; errors follow with the full
details. Every job and every `yade` command is there with its duration and result. Keys, tokens and passwords are
masked. Files older than 30 days are deleted. "Settings › About and updates › Open log folder" opens the folder; when
you report a problem, attach the file of the day. `YADE_LOGS` moves the folder.
