# Updates, log and troubleshooting

## About and updates

Settings › **About and updates** shows the version, whether it is installed or portable, and the update state.
**Check for updates** looks at once, **Update now** installs a new version (the manager restarts), and **Also offer
prereleases** takes test versions too. The manager checks by itself at start and every six hours ([chapter 3](03-installation.md#updates)).

## The diagnostic log

Manager, installer and command line write to one log file per day. **Open log folder** (Settings › About and updates)
opens the folder:

```text
%LOCALAPPDATA%\yaar\logs\yaar-2026-12-18.log
```

Each line holds time, level, who wrote it (`manager`, `cli`, `install`) and what happened; errors follow with the full
details. Every job and every `yaar` command is there with its duration and result. Keys, tokens and passwords are
masked. Files older than 30 days are deleted. When you report a problem, attach the file of the day.

**Timing** (source `perf`): when navigation feels slow, the log shows where the time goes – one line per page load
(background read, UI update, number of rows), per navigation (building the page, saving the settings) and per drawing
of a page on the UI thread (with the number of table rows), for example:

```text
perf  navigate rules · RulesPageViewModel · page created 3 ms · settings saved 1 ms
perf  RulesPageViewModel · Reading rules · read 840 ms · apply 120 ms · rows 412 · item2 5
perf  rendered RulesPageViewModel (loaded) · 650 ms on the UI thread · 412 table rows
```

## Repository cache

YAAR keeps a local copy of each code repository it reviews and reads only the changed files of a pull request.
Settings › **Repository cache** › **Show sizes** lists the size per repository; **Prune** removes copies older than 7
days and keeps the cache under 10 GB.

## Messages

Every error says what to do. The manager shows it on the page (in red) or in the jobs list; the command line starts it
with `error:`. The most common ones:

### Setup and sign-in

| Message | Cause | Fix |
|---|---|---|
| `git not found; install git 2.44 or newer` | git is missing or too old | install Git for Windows, start the manager again |
| `… is not set and no key is stored …` | no API key on this computer | Settings › Model source: enter the key and **Save** |
| The buttons Measure, Improve or Review are missing; `no model access …` | no API key and no GitHub Copilot sign-in on this computer | **Set up model access** on the page, or Settings › Model source ([Without model access](11-models.md#without-model-access)) |
| `no model endpoint configured (only GitHub Copilot) …` | something needs the endpoint, but only Copilot is set up | Settings › Model source: choose **Both** and give the endpoint |
| `GitHub Copilot models not available (…) …` | not signed in to Copilot, or no license | **Sign in to GitHub Copilot**, then try again |
| `GitHub Copilot sign-in failed: …` | the code expired or was not confirmed | sign in again; your GitHub account needs a Copilot license |
| Model check: `401` | the key is wrong or has no access to this model | ask for a new key or access; store it again |
| Model check: `429` | token limit or too many requests | wait, lower "Model calls at the same time", or add GitHub Copilot as second source |
| Check of the code repository fails with 401 | the Windows sign-in is not accepted by the server | a personal access token in `YAAR_AZDO_TOKEN` ([chapter 2](02-requirements.md#sign-in-to-azure-devops)) |
| `git … failed … Author identity unknown` (release) | git does not know your name for the commit | in a terminal: `git config --global user.name "Your Name"` and `git config --global user.email "you@example.local"` |

### Projects and rules

| Message | Cause | Fix |
|---|---|---|
| `rule folder is on 'X', project expects 'Y'` | someone switched branches in the rule folder | **Copy command** under the project and run it in the rule folder |
| `unknown model '…'; available: …` | the model of a rule or of the gym does not exist here | choose another model for the gym ([chapter 5](05-projects.md#gym-models-and-default-model)), or set up the other source ([chapter 11](11-models.md)) |
| `model: missing, and yaar.json has no defaultModel` | a rule has no model and the project has no default model | set the default model ([chapter 5](05-projects.md#gym-models-and-default-model)) |
| **Refresh** lists errors | a rule file has a wrong header | fix the named line; the message says which field |
| `OpenCode did not open: …` | Windows knows no program for the link, or the path is wrong | choose another way under Settings › OpenCode and try **Open OpenCode** ([chapter 3](03-installation.md#opencode-does-not-open)) |

### Gym

| Message | Cause | Fix |
|---|---|---|
| `… is already being measured …` | the same rule is being measured | wait; the page Gym shows it |
| `gate 1 failed: …` | a bad case was found too rarely | **Improve in OpenCode**, measure again |
| `gate 2 failed: …` | a finding on a good case | improve "Do not flag", measure again |
| `incomplete: N runs could not reach the model (×)` | network, VPN, time-out or the model source failed; the cause is listed below | check the connection, **Measure again** |
| `stopped: model not reachable (…)` | every run of a case failed to reach the model | check network/VPN or sign-in; the next model is measured |
| `measurement is older than …; measure again` | rule or cases changed after measuring | **Measure again** |
| `other changes are staged; commit or unstage them first` | staged files in the rule folder | commit them, or `git restore --staged .` in the rule folder |

### Review

| Message | Cause | Fix |
|---|---|---|
| `pull request … has no merge commits from Azure DevOps yet …` | Azure DevOps has not computed the merge yet, or there is a conflict | open the pull request in the browser, resolve a conflict, run again |
| `… did not return a JSON object (… characters of text …)` | the model answered with text, also when asked once more; the rule checked nothing, its cost counts | run again; when it happens often with one rule, measure it with another model |
| `… did not return a JSON object (cut off at … output tokens)` | the answer was too long | make the rule or its **Finding** section narrower |
| `… did not return a JSON object (empty answer …)` | the model sent nothing; the finish reason says why, for example a content filter of the endpoint | run again, or use another model |
| `tool round limit reached` | the model asked for more files although it was told to answer | name the files to read in the **Instructions** of the rule, or use another model |
| `pull request changed since the review …` | new commits since the review; posting is refused | **Run again** |
| `Usage statistics: not recorded, the rule folder has no remote 'origin' …` | the rule folder is not a clone of a shared rule repository | statistics need a shared rule repository; the review itself is fine |
| `… push to yaar-stats failed …; … records stay in the outbox` | no write access to the rule repository, or no network | get write access, the next daily collection tries again |
| `Results stay local: push of branch 'yaar-gym/…' refused …` | no right to create branches in the rule repository | ask for "Create branch" and "Contribute to pull requests"; the next measurement sends the result along |
| `Pull request … waits for: Minimum number of reviewers …` | a branch policy of the rule branch needs a reviewer | the pull request completes once it is approved; or ask the Azure DevOps administrators for an exception for `yaar-gym/*` |
| `Rule repository not reachable, data of …` (Costs) | no network or no access when the page read the rule repository | the page shows the last data; **Refresh** when the connection is back |

## Still stuck?

Look into the log of the day (above). Open an issue with the message, the relevant lines of the log and the version
from Settings › About and updates – without project data, keys or addresses of your company.
