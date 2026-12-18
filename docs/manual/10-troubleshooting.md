# Messages and troubleshooting

Every error starts with `error:` and says what to do. The most common ones:

## Setup and sign-in

| Message | Cause | Fix |
|---|---|---|
| `git not found; install git 2.44 or newer` | git is missing or too old | install Git for Windows, open a new terminal |
| `environment variable YADE_API_KEY is not set and no key is stored; run 'yade models key set'` | no API key on this computer | `yade models key set`, or `yade setup` |
| `no model endpoint configured (only GitHub Copilot); run yade setup to add one` | a command needs the endpoint, but only Copilot is set up | `yade setup`, model source `3` |
| `GitHub Copilot models not available (…); sign in with 'yade models copilot login' …` | not signed in to Copilot, or no license | `yade models copilot login`, then try again |
| `You are not signed in to GitHub Copilot on this computer.` (setup) | model source 2 or 3, you answered "n" to the sign-in | `yade models copilot login` |
| `GitHub Copilot sign-in failed: …` | the code expired or was not confirmed | `yade models copilot login` again; your GitHub account needs a Copilot license |
| Model check: `FAIL 401` | the key is wrong or has no access to this model | ask for a new key or access; `yade models key set` |
| Model check: `FAIL 429` | token limit or too many requests | wait, or switch to Copilot: `yade setup`, source `2` or `3` |
| Access check of the repository fails with 401 | Windows sign-in is not accepted by the server | set a personal access token in `YADE_AZDO_TOKEN` (chapter 2) |

## The assistant does not run yade

The assistant answers in its own words, says it does not know `yade`, or reports "command not found".

1. In a **new** terminal, run `yade --version`. If that fails, `yade` is not on the PATH: run `yade setup` again in the
   unpacked folder and answer `y` to the PATH question.
2. Close OpenCode or Copilot CLI **completely** and start it again: it reads the PATH and the skills only at start.
3. Still not? Check that the skills are in `%USERPROFILE%\.agents\skills` (folders `yade-rules`, `yade-review`, …).
4. After an update, `yade --version` shows the commit and the path of the running `yade.exe` – check it is the new one.

## Projects and rules

| Message | Cause | Fix |
|---|---|---|
| `rule folder is on 'X', project expects 'Y': git checkout Y` | someone switched branches in the rule folder | `git checkout Y` in the rule folder |
| `unknown model '…'; available: …` | the model of a rule or in `gym.models` does not exist here | pick one from the list: `yade models select --project <name>`, or set up the other source (chapter 9) |
| `model: missing, and yade.json has no defaultModel` | a rule has no model and the project has no default model | `yade projects edit <name>`, step 3/4 |
| `rules validate` lists errors | a rule file has a wrong header | fix the named line; the message says which field |

## Gym

| Message | Cause | Fix |
|---|---|---|
| `… is already being measured …` | the same rule is being measured | wait; `yade gym status` |
| `N measurements are running …; at most N at once` | the limit of parallel measurements is reached | wait, or `--max-measurements <n>` |
| `gate 1 failed: …` | a bad case was found too rarely | improve the rule, measure again |
| `gate 2 failed: …` | a finding on a good case | improve "Do not flag", measure again |
| `incomplete: N runs could not reach the model (×)` | network, VPN, time-out or the model source failed; the cause is listed below | check the connection, measure again |
| `measurement incomplete: … could not reach the model; measure again` | release of an incomplete measurement | measure again |
| `stopped: model not reachable (…)` | every run of a case failed to reach the model | check network/VPN or sign-in; the next model is measured |
| `measurement is older than …; measure again` | rule or cases changed after measuring | measure again |
| `other changes are staged; commit or unstage them first` | staged files in the rule folder | commit or `git restore --staged .` |

## Review

| Message | Cause | Fix |
|---|---|---|
| `pull request … has no merge commits from Azure DevOps yet …` | Azure DevOps has not computed the merge yet, or there is a conflict | open the pull request in the browser, resolve a conflict, try again |
| `no review of pull request …; run yade review run first` | `show`, `apply` or `false-positive` without a review | `yade review run --project <name> --pr <id>` |
| `pull request changed since the review …; run yade review run again` | new commits since the review | run the review again |
| `Usage statistics: not recorded, the rule folder has no remote 'origin' …` | the rule folder is not a clone of a shared rule repository | statistics need a shared rule repository; the review itself is fine |
| `error: <url>: push to yade-stats failed …; … records stay in the outbox` | no write access to the rule repository, or no network | get write access (in a pipeline: "Contribute" and "Create branch" for the build identity), run `yade stats collect` again |

## Still stuck?

Look into the diagnostic log of the day, `%LOCALAPPDATA%\yade\logs\yade-<yyyy-MM-dd>.log` (in the manager: Settings ›
About and updates › "Open log folder"). Every `yade` command and every job of the manager is there with its duration
and result; a failure shows the last lines of output or the full error. Keys and tokens are masked.

Run the command yourself in a terminal (the assistant shows which one it ran) to see the full message, and open an
issue with the message, the relevant lines of the log and `yade --version` – without project data, keys or URLs of your
company.
