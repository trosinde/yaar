# The command line and your AI assistant

Everything the manager does, the command line `yaar` does too – on the same files. You use it

- from **OpenCode** or **GitHub Copilot CLI**, by asking in plain words; a YAAR **skill** tells the assistant which
  `yaar` command to run,
- in a **terminal**, for scripts and scheduled tasks,
- in the **build pipeline** ([chapter 14](14-pipeline.md)).

The setup puts `yaar` on your PATH and the skills where OpenCode and Copilot CLI find them. Restart OpenCode after
installing or updating, so it reads both.

## The manager and the command line side by side

| In the manager | Ask your assistant | Command |
|---|---|---|
| Setup assistant | – | `yaar setup` |
| Settings › Project | – | `yaar projects add`, `yaar projects edit demo`, `yaar projects sync demo` |
| Rules | "show the rules of demo" | `yaar rules list --project demo` |
| Rules › Refresh | – | `yaar projects sync demo`, `yaar rules validate --project demo` |
| Rules › Update wiki | "publish the wiki of demo" | `yaar rules wiki --project demo --publish` (writes the examples too) |
| New rules › Review comments | "find rules in the review comments of demo" (skill `yaar-rule-discovery`) | `yaar rules discover reviewers --project demo`, `yaar rules discover collect --project demo`, `yaar rules discover analyze --project demo` |
| Rules › Update template | "write a new rule for demo" (skill `yaar-new-rule` uses the templates) | `yaar rules template --project demo --publish` |
| Measure (gym) | "measure DEMO-001 in demo" | `yaar gym measure --project demo DEMO-001` |
| Gym › results | "show the gym results of DEMO-001" | `yaar gym show --project demo DEMO-001` |
| Measure untested | "work through the untested rules of demo" | skill `yaar-gym-batch` |
| Improve in OpenCode | "DEMO-001 does not pass, improve it" | skill `yaar-gym-improve` |
| Release panel | "release DEMO-001" | `yaar gym classify --project demo DEMO-001`, `yaar gym release --project demo DEMO-001` |
| Open pull requests | "which pull requests are open in demo?" | `yaar review prs --project demo` |
| Run review (one pull request) | "review pull request 42 in demo" | `yaar review run --project demo --pr 42` |
| Run review now (all open) | "run the open pull requests of demo against the code rules" | skill `yaar-review-batch` |
| Last run | "show the overview" | `yaar review overview --project demo --pr 42,43,44` |
| Last run › Group findings | – | `yaar review group --project demo`, then with `--yes` |
| Going through findings | "go through #42" | `yaar review show`, `yaar review apply`, `yaar review false-positive` |
| Report a missed problem | – | `yaar review missed --project demo --pr 42 --rule DEMO-001 --file src/Shop/OrderWorker.cs --line 11 --comment "The exception is swallowed."` |
| Settings › Models | – | `yaar models list` |
| Settings › Model source | – | `yaar models key set`, `yaar models copilot on`, `yaar models copilot login` |
| Settings › Repository cache | – | `yaar cache list`, `yaar cache prune` |
| Settings › Export and import | – | `yaar settings export my.yaar-settings`, `yaar settings import my.yaar-settings --dry-run` |
| Shared results › Sync | – | `yaar review sync --project demo` |
| Settings › Export and import › Review results | – | `yaar review export demo.yaar-reviews --project demo`, `yaar review import demo.yaar-reviews --dry-run` |
| Automation › usage statistics | – | `yaar stats collect --project demo`, `yaar stats show --project demo` |
| Reporting | "write the quality report of demo for December" | `yaar report quality --project demo`, `yaar report effectiveness --project demo`, `yaar report coverage --project demo`, `yaar report costs --project demo`, `yaar report performance --project demo` |

`--project <name>` stands for the code repository and the rule folder of a project; all commands are in the
[Reference](15-reference.md).

## Install with the zip

For build pipelines and for people who work only in a terminal: download `yaar-<version>-win-x64.zip` from the
[newest release](https://github.com/trosinde/yaar/releases/latest) and unpack it into a folder of its own, for example
`%LOCALAPPDATA%\Programs\yaar`. It contains `yaar.exe`, the skills, the manual as PDF and the demo rules. No admin
rights are needed. Then, in a terminal in that folder:

```text
.\yaar setup
```

The setup asks five things; **Enter always keeps what is already set**, so you can run it again at any time:

1. **Skills** – copies the YAAR skills to `%USERPROFILE%\.agents\skills`.
2. **Model source** – `1` API key and endpoint, `2` GitHub Copilot, `3` both, `4` none for now (reviews and
   training stay off; commands that need a model stop and say so).
3. **API key and endpoint** – only for `1` and `3`; the key is stored encrypted.
4. **Model check** – with GitHub Copilot and nobody signed in, it offers the sign-in with a code in the browser; then
   it lists the models and tests each endpoint model.
5. **Project and PATH** – your first project (as `yaar projects add`), and whether to put `yaar` on your PATH –
   answer `y`, your assistant needs to find it.

In a new terminal, `yaar --version` shows the version, the commit and the path of the running `yaar.exe`. With the zip
there are no automatic updates: unpack the new zip over the old folder and run `yaar setup` again, pressing Enter
everywhere.

## Projects in the terminal

```text
yaar projects add
```

asks step by step – code repository and target branch, rule repository and branch, working folder, models – checks
each answer at once and saves only at the end. Then:

```text
yaar projects                    list all projects
yaar projects show demo          show the summary of one project
yaar projects edit demo          the same questions, the stored values as defaults
yaar projects sync demo          fetch the newest rules of the rule branch
yaar projects remove demo        forget the project (deletes nothing in the repositories)
yaar models select --project demo   choose the gym models
```

## Rules in the terminal

```text
yaar rules list --project demo
```

prints the same table as the page Rules; `--active` shows only the rules in review. Ask your assistant "show the rules
of demo" and it shows the table as it is.

```text
yaar rules discover reviewers --project demo [--from 2026-01-01] [--to 2026-12-31]
yaar rules discover collect --project demo [--reviewers ada@example.local,ben@example.local] [--since-last]
yaar rules discover analyze --project demo [--yes]
yaar rules discover candidates --project demo
yaar rules discover create --project demo --candidates c1,c3
yaar rules discover cases --project demo --candidates c2
yaar rules discover skip --project demo --candidates c4
```

`reviewers` lists, alphabetically and without counts, everyone who opened a review thread in the completed pull
requests of the period (default: the last twelve months); `[x]` marks the people chosen in `yaar.json`. `collect`
keeps the review comments of the chosen people (or of `--reviewers` for one run) in `comments.jsonl` of the local data
folder and prints what reading them would cost; `--since-last` adds only what was closed since the last run. Without
anyone chosen it stops. `analyze` prints what reading the collected comments costs and reads them only with `--yes`,
with the default model of `yaar.json` and without OpenCode; it prints the candidates with keys `c1`, `c2`, … `candidates`
shows them again. `create` writes the named candidates as English draft rules with a synthetic bad and good case and
prints the `yaar gym measure` command for each, `cases` adds a case to the rule that already covers a candidate, `skip`
notes it in `evaluation/discovery.md`. The skill `yaar-rule-discovery` runs these commands for you.

```text
yaar rules improve --project demo DEMO-001 [--case-only] [--yes]
yaar rules improve --project demo DEMO-001 --show | --accept | --reject
```

`improve` prints what one proposal costs and asks the model only with `--yes`: the step that applies, the change of the
rule text as a diff and a synthetic case. `--case-only` keeps the text and asks for a case. `--accept` writes it and notes
the round in `improvements.md`, then measure again with `yaar gym measure`; `--reject` drops it; `--show` prints the open
proposal. After three rounds without passing it stops and leaves the decision to you.

## Measure and release in the terminal

```text
yaar gym measure --project demo DEMO-001
```

prints one line per model call while it runs and the boxes per case at the end, exactly as the page Gym
([chapter 7](07-gym.md)). `--all` measures every model completely, for example to compare models. `yaar gym status`
shows running measurements, also those of the manager. As in the manager, the result goes to the rule branch through a
pull request that completes by itself; `--no-push` keeps it local.

```text
yaar gym show --project demo DEMO-001          the last measurement as a table, with cost per model
yaar gym show --project demo DEMO-001 --list   all measurements of the rule
yaar gym classify --project demo DEMO-001      propose level and severity (one model call)
yaar gym release --project demo DEMO-001 --severity major
yaar gym release --project demo DEMO-001 --status released
yaar gym release --project demo DEMO-001 --status observe     demote
yaar gym release --project demo DEMO-001 --status draft --reason "the model cannot see the callers"
                                                              back to draft, with the reason in the commit message
```

The release goes to the rule branch through a pull request that completes by itself, as the gym results do;
`--no-push` makes a local commit instead (push it yourself with `git push`), and a rule folder without a remote
`origin` always gets the local commit. A test case from a local file:
`yaar gym add-case --project demo DEMO-001 --name "bad: exception swallowed" --expect finding --file src/OrderWorker.cs --from .\sample.cs --line 11`.

## Improve a rule on a pull request

You have a rule – new or not yet good enough – and a real pull request where it should find something, or where it
found something wrong. Ask your assistant:

```text
try DEMO-001 on pull request 42 in demo
```

The skill `yaar-improve` runs only this rule on the pull request (`yaar review run --project demo --pr 42 --rule
DEMO-001`; nothing is posted), shows each finding with the code around it and asks you: **correct**, **wrong** (it
becomes a good test case) or **skip**. It asks whether the rule missed something – file and line become a bad test
case – and proposes a change to the rule text; you decide, and it runs the rule again. Then measure it in the gym.

## Review in the terminal

```text
yaar review prs --project demo
yaar review run --project demo --pr 42
```

```text
PR 42 Add order worker (Max Muster) feature/order-worker -> main
Rules: DEMO-001, DEMO-003, DEMO-004
[1] [major | L2] DEMO-001 src/Shop/OrderWorker.cs:11 The catch block ignores the InvalidOperationException; nobody notices that the work failed.
    Code: catch (InvalidOperationException)
    Fix: Log the InvalidOperationException, or remove the catch block.
1 finding · 0.003 USD · saved …\reviews\…-pr42.json
```

A second run at the same commit runs only rules without a result – new, changed or failed ones – and says how many it kept;
`--all` runs every rule again. With `--rule <id>` the rule always runs. The numbers of the findings are those of the saved
review, as `apply` and `show` use them.

Which rules run: by default all rules in observe and released; `--rule DEMO-001` exactly this rule, whatever its
status; `--category <name>`, `--status released|observe` and `--set <name>` narrow it and combine.

```text
yaar review show --project demo --pr 42 --finding 1      the finding with its code
yaar review apply --project demo --pr 42 --finding 1     post it as a comment, once
yaar review false-positive --project demo --pr 42 --finding 1 --reason "The caller logs it."   wrong: a good test case
yaar review overview --project demo --pr 42,43,44,45     the table of the page Last run
yaar review overview --project demo --open               the same as a page in the browser
```

The skill `yaar-review` goes through the findings with you; `yaar-review-batch` reviews all open pull requests after
one question and shows the overview.

## Usage statistics

Every review over several rules notes per rule whether it was applicable, checked without finding, found something,
or failed – with tokens, cost and the status of the rule, never code or finding text. A single-rule run (`--rule`) and a
review with statistics switched off in `yaar.json` are noted for the cost only, so they count in **Reporting › Costs**
but not in `show`. Without a remote `origin` the notes stay on this computer.

```text
yaar stats collect --project demo     move the notes into the rule repository, branch yaar-stats
yaar stats show --project demo        one row per rule in review, with marks
```

`collect` needs no input, so the manager's daily collection ([chapter 9](09-automation.md)), a scheduled task or a
pipeline step can run it; the manager also runs it at the end of every review run. `show` has a column **Training USD**
with the cost of the rule's gym measurements. From 20 reviews on, `show` marks rules that were **never applicable** or found **no
finding** – candidates for a cheaper model, narrower files, or retiring. `--since 2027-01-15` counts only reviews from
that day on.

## Reports

The four reports of the manager's **Reporting** area ([chapter 10](10-reports.md)) also come from the command line, as
Markdown for a mail or a wiki page, or as JSON for your own evaluation:

```text
yaar report quality --project demo --from 2026-10-01 --to 2026-12-31    quality report over the saved reviews
yaar report quality --project demo --with-observe                       also count the observe rules
yaar report effectiveness --project demo --threads                       rule effectiveness, with the comment threads
yaar report coverage --project demo --group "[Demo]\Architecture"        review coverage of a reviewer group
yaar report costs --project demo --format csv --out costs.csv            costs of the whole team
yaar report performance --project demo --format json                     reviews per period, time and cost per rule, marks
```

Without `--from` and `--to` a report covers the last 90 days; `--format json` gives the numbers as JSON (costs: `csv`; performance always
covers day, week, month and year),
`--out` writes a file instead of the screen. The quality report reads only the saved reviews and says how many pull
requests it left out because they have no review at their current commit. `--review-new` reviews them first, like
**Review n new PRs** in the manager: without `--yes` it only shows what that costs. `--open-prs` takes the open pull
requests of the period too. `--mine` (quality and coverage) keeps only the pull requests of the person signed in to
Azure DevOps.

## Skills

| Skill | Say for example |
|---|---|
| `yaar-rules` | "show the rules of demo" |
| `yaar-improve` | "try DEMO-001 on pull request 42" |
| `yaar-gym` | "measure DEMO-001", "release DEMO-001" |
| `yaar-gym-results` | "show the gym results of DEMO-001" |
| `yaar-gym-batch` | "work through the untested rules of demo" |
| `yaar-gym-improve` | "DEMO-001 does not pass, improve it" |
| `yaar-examples` | "write examples for DEMO-001" |
| `yaar-wiki` | "publish the wiki of demo" |
| `yaar-new-rule` | "write a rule that forbids empty catch blocks in demo" |
| `yaar-rule-check` | "check the rules of demo", "is DEMO-001 a good rule?" |
| `yaar-rule-discovery` | "find rules in the review comments of demo" |
| `yaar-review` | "review pull request 42 in demo" |
| `yaar-review-batch` | "run the open pull requests of demo against the code rules" |

## The assistant does not run yaar

The assistant answers in its own words, says it does not know `yaar`, or reports "command not found":

1. In a **new** terminal, run `yaar --version`. If that fails, `yaar` is not on the PATH: with the setup, repair it in
   Windows Settings › Apps; with the zip, run `yaar setup` again and answer `y` to the PATH question.
2. Close OpenCode or Copilot CLI **completely** and start it again: it reads the PATH and the skills only at start.
3. Still not? Check that the skills are in `%USERPROFILE%\.agents\skills` (folders `yaar-rules`, `yaar-review`, …;
   the manager shows it in Settings › OpenCode).
