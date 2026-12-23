# The window

The YAAR Manager has one window and an icon in the notification area of the taskbar. It works on the same files as
the command line: what you set up in one is there in the other.

## Look

The manager has one dark look, "Night Ops", whatever Windows uses for apps: dark surfaces, one light green accent for
the next step, monospace for ids, paths, commits and numbers. Severity is always a coloured square and a word or a
number: red critical, orange major, grey minor. On Windows 11 the title bar has the same colours; Windows 10 shows its own
dark title bar.

## Areas and navigation

The **activity bar** on the far left switches the area. The active one has a green bar:

| Area | What you find there | Number on the icon |
|---|---|---|
| **To do** | the start page: everything that waits for you, from Review and Train | findings and rules waiting |
| **Review** | **Open pull requests** and **Last run** ([chapter 8](08-review.md)) | findings waiting for your decision |
| **Train** | **Rules**, **Gym** and **New rules** (rules from review comments, [chapter 6](06-rules.md)) | rules waiting for their next step |
| **Reporting** | four read-only reports ([chapter 10](10-reports.md)) | – |
| **Settings** (the gear at the bottom) | the **Setup assistant**, which goes through everything a project needs step by step, and below it each section by itself | – |

The numbers are as of the last time a page read the pull requests or the rules; opening **To do** reads both again.

- The **side bar** next to it shows only the pages of the chosen area. **To do** is a single page, so it has no side bar.
  Each area remembers its last page, also after a restart.
- The **header** is the same on every page: the **project** you work on, the search and, on the right, the running jobs.
  When the rule folder is on another branch than the project expects, a yellow line below the header says so and offers
  **Copy command** with the `git checkout` – the manager never switches the branch itself.
- The **status bar** at the bottom shows the current project in the green segment, next to it the code repository, the
  target branch and where the rules come from, the status of the manager (for example "Ready · 1 project"), the running
  jobs and, on the right, the version and its update state (a click opens Settings › About and updates).

## Back

Above the title of a page stands where you came from, for example **← Open pull requests** or **← Findings of #42**. A click
leads back there, whichever way you took: from a list, a report, the search, a job or the side bar. **Alt+←** and the back button
of the mouse do the same. Several steps go back one after the other.

The page comes back as you left it – filter, ticked rows, tab, chosen finding and a comment you have not finished – with its numbers
read again. Another project starts anew, so nothing leads back there, and so does a restart.

## Links to rules and pull requests

Wherever the id of a rule or the number of a pull request stands, it is a link – in tables, in the column headers of **Last run**, in the
reports. A rule opens in **Train**. A pull request opens its findings, also when the review found nothing; one that was not reviewed yet
opens in the browser and has a **↗** behind its number. A rule that is no longer in the rule folder, for example in an old report, is
plain text. **Back** leads to the page you came from.

## Search

**Search rules and projects** (or Ctrl+K) finds rules of the current project by id or a word of the title, and
projects by name. Enter or a click opens the first hit: a rule opens its detail page, a project becomes the current
project. Escape closes the search.

![The search over the page "To do": the word "dispose" finds the rule DEMO-003 Dispose disposable fields](images/search.png)

## Jobs

Everything that can take longer than a moment runs as a **job** in the background: measurements, review runs,
releases, syncs, updates, and reports that fetch data. The window stays usable, you can leave the page, and closing the window keeps jobs running.

When a job runs longer than a second, a ring appears at the top right of every page: filled by the part done (for
example "1 running · 75 %"), or spinning while the amount is not known. A click on the ring opens the list of jobs – running ones first, newest
first; the list scrolls – with name, start time, a bar, the current step and the error of a failed job. The name of a
review run, a report, a refresh, a push or a wiki update is a link back to its page. **Stop** ends a job that can stop; **Clear
done** empties the list. A job that failed after you moved on stays in the list with its error ("1 failed" next to the
ring). While a review runs, a bar above every other page shows its step; **Show** opens the run again.

| Job | Step shown | Stop |
|---|---|---|
| Review run | `#12 · fetching the repository …`, `#12 · 3 of 9 rules` | yes – reviews finished before stay saved |
| Measurement (gym) | `12 / 40 calls · about 2 min left` | yes – nothing is saved |
| Release | `committing …`, `pushing …` | no |
| Update wiki | `writing examples and pages, committing, pushing …` | no |
| Read costs | `fetching the usage records …`, `reading gym result 12 of 40 …` | yes – after the running git command |
| Read quality report, comment threads, who wrote review comments | `reading the pull requests of the period …` | yes |
| Read review coverage | `reading the completed pull requests and their votes …` | no |
| Model check, GitHub Copilot sign-in | `checking the models …`, `waiting for the sign-in …` | no |
| Update | `downloading 45 %`, `installing …` | no |

Short reads (rules, pull requests, the code of a finding) show a wait indicator on the page itself.

## Tray icon

Closing the window keeps the manager running in the tray. A click on the icon opens the menu, a double-click opens the
window.

![The tray menu: status, the project demo, Open manager, Go through findings, Run review now, Run automation now, Pause automation, Start with Windows and Exit](images/tray.png)

The menu shows the status and your projects (a click opens the window on that project), and **Open manager**, **Go
through findings (n)** – the findings of the current project that wait for a decision, straight into the queue –,
**Run review now** – the open pull requests with your last filters, as on To do; not shown without model access –, **Run
automation now**, **Pause automation** / **Resume automation** ([chapter 9](09-automation.md)), **Start with Windows**
and **Exit**. "Exit" asks while jobs run.

The icon is a dark "Y" whose right arm runs out into a check mark, on a light green tile; the same icon marks the
window, the taskbar entry, the start menu, the notifications, `yaar.exe` and the setup. If Windows still shows the old
icon after an update, sign out and in again once. A red dot means YAAR cannot work yet (no model source or no project), a grey
tile that the automation is paused.

## Settings

The gear at the bottom left opens the settings. The side bar lists the **Setup assistant**, below it its five steps as
sections, then what the assistant does not ask for. A ✓ or ! next to a section says whether it is done or something is missing;
the reason stands below the title of the section.

| Section | What you do there | Chapter |
|---|---|---|
| Model source | GitHub Copilot, endpoint with key, or both; key variable, clear the key | [11](11-models.md) |
| Models | check the models, sign in to GitHub Copilot; prices per million tokens | [11](11-models.md) |
| Project | the form of the current project; add, refresh or remove projects; rule repository settings | [5](05-projects.md) |
| Gym models | the gym models and the default model; minimum cases | [7](07-gym.md#choose-the-models) |
| OpenCode | whether OpenCode and the YAAR skills are found; **Download OpenCode Desktop** when not; own path | [3](03-installation.md) |
| Shared results | the YAAR server of the current project: address, project name there, results key, certificate | [3](03-installation.md#sharing-reviews-in-a-team) |
| AI assistants | the YAAR skills for Claude, GitHub Copilot and OpenCode, command line and desktop | [3](03-installation.md#ai-assistants) |
| Automation and posting | scheduled runs, budget, parallel model calls, posting per author | [9](09-automation.md) |
| Notifications | tray notifications after automatic runs | [9](09-automation.md) |
| Repository cache | size per repository, prune old ones | [12](12-troubleshooting.md) |
| Export and import | your settings as one file, for another computer or as a backup; a password only with the API key; below it the review results of a project, for another computer or YAAR Web | [3](03-installation.md#you-have-yaar-on-another-computer-already), [3](03-installation.md#take-the-review-results-along) |
| About and updates | version, check and install updates, prereleases, **Open log folder** | [12](12-troubleshooting.md) |

The first five show the same form as the step of the assistant; below the line stands what only the settings have. **Open in the
setup assistant** at the top right goes to the step. What you typed stays on the way.
