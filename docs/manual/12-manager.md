# The YADE Manager

The YADE Manager is the window and tray icon that the setup `Yade-win-Setup.exe` installs (see
[Installation and setup](03-installation.md#with-the-setup)). It works on the same files as the command line: what you
set up in one is there in the other.

This version holds the frame, the setup assistant, the settings, **training** (rules, gym, release) and **review**
(to do, pull requests, runs, the finding queue). Reports follow in a later version; their pages already show what they
will do and when they come.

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
- Top right: the ring for running jobs (opens the jobs list). Bottom left: the version with the update state, "Setup assistant".

Closing the window keeps the manager running in the tray. Click the tray icon for the menu (status, projects, "Open
manager", "Start with Windows", "Exit"); double-click opens the window. A red dot on the icon means: no model source or
no project.

## Jobs

Everything that can take longer than a moment runs as a job in the background; the window stays usable and you can
leave the page. When a job runs longer than a second, a ring appears at the top right of every page: filled by the part
done (for example "1 running · 75 %"), or spinning while the amount is not known (sync, check). "Run review" and the
gym show a filled bar as well. A click on the ring opens the list: name, start time, a bar, current step, error,
"Stop" where the job can stop, "Clear done". A job that fails after you moved on stays in the list with its error
("1 failed" next to the ring).

| Job | Step shown | Stop |
|---|---|---|
| Review run | `#12 · reading the pull request …`, `#12 · fetching the repository …`, `#12 · 3 of 9 rules` | yes – also during a pull request; reviews saved before stay, the current one is not saved |
| Measurement (gym) | `12 / 40 calls · about 2 min left`, messages of the repository cache | yes – nothing is saved |
| Release | `committing …`, `pushing …` | no |
| Model check, GitHub Copilot sign-in | `checking the models …`, `waiting for the sign-in …` | no |
| Update | `downloading 45 %`, `installing …` | no |
| Sync rules, check repository, prune cache, examples and wiki | – | no |

Short reads (rules, pull requests, overview, code of a finding, looking for OpenCode) show a wait indicator on the
page itself.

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

## Review pull requests

**To do** is the start page: how many findings wait for a decision ("Go through 4 findings"), "Run review now" with the
category and status of your last run, the pull requests with open findings, and the rules waiting in training.

**Open pull requests** lists the open pull requests into the target branch with their last review, findings and
decisions. "Changed since review" means a new commit came in: its findings cannot be posted until it is reviewed
again. Select pull requests and "Review selected" to review only those.

**Run review** chooses category and status (observe and released, released only, observe only), all open or the
selected pull requests, and skips those without a new commit since their last review. It shows the most model calls
before you start, runs as a job and posts nothing.

**Last run** shows the overview of the saved reviews per category, as `yade review overview` does; "Open as page" opens
the same overview in the browser.

**Going through findings** shows one finding at a time, most severe first over all pull requests: rule, file and line,
the code around the line, and the comment exactly as it will be posted. Decide with a key:

| Key | Decision | What happens |
|---|---|---|
| P | Post | the comment is posted on the pull request under your account (refused if the pull request changed) |
| F | Wrong | the finding becomes a good test case of its rule; "Measure <rule> again now" is offered |
| S | Skip | nothing is posted |
| K | Back | to the previous finding |

An optional reason is kept with the decision. Decisions are stored next to the saved review, without code or finding
text; after a new commit and a new review the findings are undecided again. "Report a missed problem" adds a bad test
case for a rule, file and line of the pull request.

## Automation

Settings › **Automation and posting** lets reviews run without a click:

- **Scheduled run** – on weekdays at the times you give (for example `07:10, 13:10`). The manager puts one task per
  time into the Windows task scheduler (`YADE scheduled review 07-10`, for your user, no admin rights); it starts
  `YadeManager.exe --run-scheduled`, also when the manager is closed. A running manager takes the run over.
- **Rules** – observe + released, or released only. **Budget per run** in USD: once it is used, no further pull
  request starts; the rest waits for the next run (one pull request can go over it). Empty means no limit.
- **Skip pull requests without a new commit** – their saved results stay.
- **Model calls at the same time** (1–16, default 4) – how many rules of one pull request, or calls of a measurement,
  run at once; for reviews by hand, automatic runs and the gym. Pull requests are reviewed one after the other. Lower
  it when the endpoint limits requests.
- **Look for new pull requests every n minutes** – while the manager runs; the same run, so only new and changed pull
  requests cost model calls.
- **Collect usage statistics daily** – as `yade stats collect`.
- **Pause automation** (also in the tray menu) stops all of it; the tray icon turns grey. **Run automation now**
  starts a run at once.

**Posting per author** decides what goes out under your name after a run, per author as Azure DevOps shows the name:

| Setting | Released findings | Observe findings |
|---|---|---|
| Allow | posted by themselves (refused when the pull request changed since the review) | wait in the queue |
| Ask (default, "Everyone else") | wait in the queue | wait in the queue |
| Block | recorded as skipped, never posted | wait in the queue |

The list is stored on your computer only (`%LOCALAPPDATA%\yade\posting.json`). Each automatic decision is stored
like one of yours, with the reason `automatic: Allow for <author>`.

Settings › **Notifications**: a tray notification after a run with new critical or major findings (on), and when
findings wait for you (off). A click opens the findings of that run.

## Reporting

The switch **Reporting** at the top of the navigation shows three read-only reports of the current project. They read
the reviews and your decisions on this computer; team-wide numbers per rule stay with `yade stats show`.

**Quality report** – where pull request quality stands against the **released** rules over a period (default the last
90 days). Completed pull requests count by close date, open ones by creation ("with open pull requests").
"Review N new PRs · ≈ …" asks once and reviews those without a saved review at their current commit: completed ones
with the released rules at their last merge commit, open ones with observe and released, so the finding queue keeps
its observe findings. Unchanged pull requests are skipped, so a stopped run continues next time. Nothing is posted.
Shown: share of pull requests with critical or major, findings per pull request, cost, pull requests per month by
worst finding (red critical, yellow major, grey minor, green clean), findings by level, hotspots by folder, a table by
rule with the share of findings you confirmed, and the most notable pull requests. **Export Markdown** writes the
report to `%LOCALAPPDATA%\yade\reports` and opens it. "Fixed before merge" is not measured yet (it needs the review
history of a pull request).

**Rule effectiveness** – per rule in review: reviews, how often it was applicable, findings, your decisions (posted,
wrong, skipped) with the precision posted ÷ (posted + wrong), cost; **Read comment threads** adds the states of the
posted comments in Azure DevOps (fixed, won't fix, active). Marks:

| Mark | When |
|---|---|
| ready for released | observe, applicable on at least `minPullRequests` pull requests, precision at least `minPrecision` |
| noisy · back to gym | precision below `noisyPrecision`, at least 3 decisions |
| works | released, precision at least `minPrecision` |
| never applicable / no finding | from `stats.minReviews` reviews on |

The panel on the right shows the checklist of the selected observe rule with **Release as released** and **Back to
gym**. The thresholds live in `yade.json` of the rule repository, so the team decides with the same numbers:

```json
"release": {
  "minPullRequests": 10,
  "minPrecision": 0.8,
  "noisyPrecision": 0.7,
  "rules": { "DEMO-003": { "minPullRequests": 5 } }
}
```

It is a hint, no gate: releasing an observe rule as released that is not ready asks "… is not ready yet (…) – release
anyway?".

**Review coverage** – completed pull requests of a period and whether the **reviewer group** (its display name in Azure
DevOps, for example `[Demo]\Architecture`; kept per project) voted on them; without a group, a vote of anyone but the
author counts. Per month: with a review of the group, or YADE only. The table lists pull requests merged without such
a review where YADE found critical or major, with their folder. Persons are not ranked. Comparing human comments with
the rules comes with rule development from review comments (roadmap 7).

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
