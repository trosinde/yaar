# Local review

Review an open pull request with the rules of a project, go through the findings, post the approved ones.

```text
yaar projects [show <name> | sync <name> | remove <name>]
yaar projects add | edit <name>          (guided)
yaar projects add <name> --repo <url> [--branch <b>] (--rules <folder> | --rules-repo <url> [--rules <folder>]) [--rules-branch <b>]
yaar rules list <root> [--active] [--plain]
yaar review prs --repo <url>
yaar review run <root> --repo <url> --pr <id> [--rule <id> | [--category <name>] [--status observe|released] [--set <name>]] [--models-file <file>] [--cache <dir>]
yaar review overview <root> --repo <url> --pr <id>[,<id>…] [--all]
yaar review apply --repo <url> --pr <id> --finding <n>[,<n>]
yaar review false-positive <root> --repo <url> --pr <id> --finding <n>
yaar review show --repo <url> --pr <id> [--finding <n>[,<n>]] [--context <lines>]
yaar review missed <root> --repo <url> --pr <id> --rule <id> --file <path> [--line <n>]
```

`--project <name>` replaces `<root>` and `--repo` with the project's rule folder and repository.

## Projects

`projects.json` in the local application data folder (`%LOCALAPPDATA%\yaar\projects.json`, or `YAAR_PROJECTS`). It is
the user's own file and never part of a repository.

```json
{ "projects": [ { "name": "demo", "repository": "https://devops.example.local/tfs/DefaultCollection/Demo/_git/app", "branch": "main",
                  "rules": "C:\\rules\\demo", "rulesRepository": "https://devops.example.local/tfs/DefaultCollection/Demo/_git/rules", "rulesBranch": "main" } ] }
```

`yaar projects add` asks step by step, checks every answer and saves only after the summary:

1. **Source code**: Azure DevOps repository URL (access is checked at once) and the **target branch**; only pull
   requests into it are reviewed. No local clone is needed; the repository cache fetches pull requests.
2. **Rule repository**: a git URL (cloned into a working folder, default `%LOCALAPPDATA%\yaar\rules\<name>`) or a
   local folder, and the **rule branch** whose rules apply. The rules are validated and counted.
3. **Models** (needs `yaar setup`): the gym models (`gym.models` of `yaar.json`) and the **default model**
   (`defaultModel`, used by rules without their own `model`), each shown with the current value; Enter keeps it,
   a number from the model list changes it. Rules without model cannot be loaded while no default is set.
4. **Summary**, then save.

`yaar projects edit <name>` asks the same with the stored values as defaults. `yaar setup` shows the default model
of every project and lets you keep or change it. Every command with `--project` stops when
the rule folder is not on the rule branch (it never switches branches); `yaar projects sync <name>` fetches the rule
repository and fast-forwards the rule branch. `yaar review prs --project` lists only pull requests into the target
branch.

`yaar rules list` shows per rule: category, status, level, severity, bad and good cases, last measurement, next step.
By default it prints one table sorted by category, as a framed table in a console and as Markdown when the output goes to an agent or a file (`--plain`: one line per rule), with numbered rows and the column "In review" (yes for enabled rules
in observe or released); "Measured" gives the date and `✓ <model>` when a model passed, else `✗` with how many bad cases
were hit and how many good cases stayed clean. `--active` shows only the rules that run in a review.

## Azure DevOps

Repository URL `https://<server>/<collection>/<project>/_git/<repository>` (Azure DevOps Server on premises, also
`https://dev.azure.com/<organization>/<project>/_git/<repository>`). Sign-in: a personal access token in
`YAAR_AZDO_TOKEN` (scope Code read, and write for posting), otherwise the Windows sign-in. REST API 7.0;
`--api-version 6.0` for older servers. Git itself signs in through its credential helper.

## Run

Rules: `--rule <id>` (any status), otherwise the enabled observe and released rules, narrowed by `--category <name>`
(folder below `rules/`), `--status observe|released` and `--set <name>` (they combine; none with `--rule`). The review
file keeps the selection (`category code · released`) and the author for the overview. The change is the pull request's diff from the merge base, per rule limited to `applies_to`. Each rule
gets one model call with the same prompt as in the gym, and one more when a finding has no complete reference to the code
([gym.md](gym.md#reference-to-the-code)). Output:

```text
PR 42 Add order worker (Demo Author) feature -> main
Rules: DEMO-001
[1] [major | L2] DEMO-001 src/Demo/OrderWorker.cs:11 Exception is swallowed.
    Code: catch (InvalidOperationException)
    Fix: Log the InvalidOperationException.
1 findings · 0.001 USD · saved …\reviews\…-pr42.json
```

## Overview of several pull requests

`yaar review overview --pr 41,42,…` reads the saved reviews (no model call) and prints a matrix: pull requests as rows,
rules as columns, one symbol per cell (`✓` nothing found, `–` not applicable, `🔴`/`🟡`/`⚪` critical/major/minor with
the number of findings, `×` error), a last row with hits per rule (pull requests with a finding / pull requests
checked), the findings and the cost. Default: only pull requests with findings and rules with a hit, a traffic-light
column with the most severe finding, and one line each for clean pull requests, pull requests no rule applies to,
errors, not reviewed pull requests and rules without a hit. `--all`: every pull request and rule, in blocks of 8 rule
columns.

One table per rule category (decision 47). A category with more than 8 rules with a hit gets a narrow table that fits a
chat: it names the critical and major rules per pull request (`🟡 001 ×3, 004 ×2, +1 more`), counts the minor ones and
gives the hits per rule in one line. Below the tables is a link to the same overview as an HTML page
(`<repository>-overview.html` next to the reviews, replaced by every overview): every rule a column, the findings on
click, switches for minor findings and the full matrix. It loads nothing from the network. `--open` opens it in the
browser; `yaar review overview --project <name> --open` without `--pr` opens the last one.

`new` marks findings and pull requests that were not in the last overview of the
same selection (`<repository>-overview.json` next to the reviews). Markdown for agents and files, framed in a console.
The skill `yaar-review-batch` runs the open pull requests and ends with this overview (decision 42).

## Apply and false positives

`apply` posts each chosen finding as a comment thread on its file and line, under your account. It refuses when the
pull request got new commits since the review. A finding that has a YAAR comment already is not posted again ("Already on pull
request 42: …"), and nothing is posted when Azure DevOps does not say which comments are there. The decision is kept next to the
saved review, so the manager on this computer shows the finding as posted; changing somebody else's decision needs
`--reason`. `false-positive` stores the location as a good case
(`expect: clean`, pull request reference, no code copied) with the message of the finding and `--reason "<why it is
wrong>"` in `evaluation/feedback/<rule-id>/` ([gym.md](gym.md)); measure the rule again.

The skill `skills/yaar-review/SKILL.md` guides through these steps in OpenCode or Copilot CLI.

## Rule improvement on a pull request

Try an existing rule of any status on a real pull request without posting: `yaar review run --rule <id>` (a run with only draft
rules says "nothing is posted"), then `yaar review show` prints each finding with the code around it, the finding line
marked `>>` (`--context` lines before and after, default 3). A wrong finding becomes a good case with
`yaar review false-positive`; a problem the rule missed becomes a bad case with `yaar review missed`. Improve the rule
text, run again, then measure and release in the gym. The skill `yaar-improve` walks through this and never posts.

