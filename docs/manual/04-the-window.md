# The window

The YADE Manager has one window and an icon in the notification area of the taskbar. It works on the same files as
the command line: what you set up in one is there in the other.

## Look

The manager has one dark look, "Night Ops", whatever Windows uses for apps: dark surfaces, one light green accent for
the next step, monospace for ids, paths, commits and numbers. Severity is always a coloured square and a word or a
number: red critical, orange major, grey minor. On Windows 11 the title bar has the same colours; Windows 10 shows its own
dark title bar.

## Areas and navigation

The window has four parts: the **activity bar** on the far left, the **side bar** next to it, the page, and the
**status bar** at the bottom.

- The activity bar switches the area: **Work** (the check-list icon) and **Reporting** (the chart icon); the gear at the
  bottom opens **Settings**. The active one has a green bar. **Work** is where you train rules and review pull requests;
  **Reporting** holds three read-only reports ([chapter 10](10-reports.md)). Each area remembers its last page, also
  after a restart.
- **Project** – the project you work on. Below it: the code repository, the target branch and where the rules come
  from. When the rule folder is on another branch than the project expects, the manager says so and offers **Copy
  command** with the `git checkout` – it never switches the branch itself.
- The navigation of **Work**: **To do** (the start page), **Review** with **Open pull requests** and **Last run**,
  **Train** with **Rules**, **Gym** and **New rules** (rules from review comments, see [Rules](06-rules.md)).
- The gear opens **Settings**: the **Setup assistant** on top, which goes through everything a project needs step by step,
  and below it each section by itself.
- The side bar shows the area at the top (WORK, REPORTING or SETTINGS), then the project, the search and the navigation.
- The status bar shows the current project in the green segment, the status of the manager (for example "Ready ·
  1 project"), the running jobs and, on the right, the version and its update state (a click opens Settings › About
  and updates).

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

![The tray menu: status, the project demo, Open manager, Run automation now, Pause automation, Start with Windows and Exit](images/tray.png)

The menu shows the status and your projects (a click opens the window on that project), and **Open manager**, **Run
automation now**, **Pause automation** / **Resume automation** ([chapter 9](09-automation.md)), **Start with Windows**
and **Exit**. "Exit" asks while jobs run.

The icon is a dark "Y" whose right arm runs out into a check mark, on a light green tile; the same icon marks the
window, the taskbar entry, the start menu, the notifications, `yade.exe` and the setup. If Windows still shows the old
icon after an update, sign out and in again once. A red dot means YADE cannot work yet (no model source or no project), a grey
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
| OpenCode | whether OpenCode and the YADE skills are found; **Download OpenCode Desktop** when not; own path | [3](03-installation.md) |
| Automation and posting | scheduled runs, budget, parallel model calls, posting per author | [9](09-automation.md) |
| Notifications | tray notifications after automatic runs | [9](09-automation.md) |
| Repository cache | size per repository, prune old ones | [12](12-troubleshooting.md) |
| About and updates | version, check and install updates, prereleases, **Open log folder** | [12](12-troubleshooting.md) |

The first five show the same form as the step of the assistant; below the line stands what only the settings have. **Open in the
setup assistant** at the top right goes to the step. What you typed stays on the way.
