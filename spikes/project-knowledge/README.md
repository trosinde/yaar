# Capture and Replay – how to use it

The program reads completed pull requests, captures what the trusted reviewers know (**Capture**), and then checks whether a model that has this
knowledge says the same things as they did (**Replay**). It posts nothing and writes to no repository. The program is finished; you only run it.
Why and how: [`docs/spikes/project-knowledge.md`](../../docs/spikes/project-knowledge.md).

## Before the first run

1. Windows computer on which YAAR is set up with the project, and the .NET 10 SDK (`dotnet --version` shows 10.0.403 or newer).
2. GitHub Copilot is a model source in YAAR: `yaar models copilot on`, then `yaar models copilot login`. If YAAR reviews with Copilot already,
   this is done.
3. The trusted people are chosen in the YAAR Manager under Train › New rules.
4. Get the branch and test the program on made-up data:

```powershell
git fetch origin
git switch plan/spike-project-knowledge-update
dotnet run --project spikes/project-knowledge -- selftest --out $env:TEMP\knowledge-demo
```

It ends with "Self test passed." and names a page. Open it: it shows what you will get, with an invented web shop.

## Way 1: by hand

This costs no tokens for a coding agent; only the program calls models. Replace `<project>` by the name in YAAR and `<id>` by a model from `check`.

```powershell
function spike { dotnet run --project spikes/project-knowledge -- @args }

spike check   --project <project>                          # people, folder, model ids
spike check   --project <project> --model copilot/<id>     # one tiny call: does it answer?
spike collect --project <project>                          # last two months, no model
spike capture --project <project> --model copilot/<id>     # 10 pull requests, then the estimate for the rest
spike report  --project <project>                          # open check.html: are the entries right?
spike replay  --project <project> --estimate               # no model
spike replay  --project <project> --model copilot/<id>     # 10 pull requests, three runs each
spike score   --project <project>
spike report  --project <project>                          # open overview.html
```

Look at the numbers. If you want to go on, run `capture`, `replay` and `score` again with `--all` for the first two, then `report`.

Pull requests of another time, from which nothing is learned (example: July and August):

```powershell
spike collect --project <project> --other --from 2026-07-01 --to 2026-08-31
spike capture --project <project> --other --all
spike replay  --project <project> --other
spike score   --project <project>
spike report  --project <project>
```

## Way 2: with GitHub Copilot CLI, Claude Code or OpenCode

Start the agent in the folder of this repository and paste this. Fill in the first two lines.

```text
Project in YAAR: <project>
Model: copilot/<id>   (if I left this open, show me the list of "check" and ask)

Run the finished program spikes/project-knowledge for me. Read spikes/project-knowledge/README.md first, nothing else.
Do not write or change code. If a command fails, show me the message and stop.

Command: dotnet run --project spikes/project-knowledge -- <command> --project <project>

1. selftest (without --project). It must end with "Self test passed."
2. check, then check --model <model>.
3. collect. Tell me the counts. If it says STOP, stop.
4. Wait for my yes. Then capture --model <model>, then report. Tell me the cost, the estimate for the rest and the path of check.html. I look at the
   entries there.
5. Wait for my yes. Then replay --estimate, and tell me the number.
6. Wait for my yes. Then replay --model <model>, score, report. Tell me the path of overview.html.
7. Wait for my decision whether capture and replay run again with --all.
8. Only when I ask for the second step: the commands under "Second step" in the README, in that order, with --run rework. Wait for my yes before
   "capture --rework" and before "replay --rework".

Never open or print the files in the local folder of the program: they hold real code and comments. The output of the commands is enough.
Never post anything, never commit or push, never use --unclear without asking me.
```

## Second step: the rework itself

The first step learns only where a trusted person left a comment. The second adds what was changed between the state the reviewers saw and the
merge, also where nobody commented and a trusted person only voted – for example after a talk. It reads nothing twice: rework at a comment that
is captured already is skipped, known entries are confirmed instead of written again, and the runs that were done are not run again.

You can go on in the same folder: what exists stays valid, and every number stays available without the second step. If you want to keep
the first run untouched as a reference, work in a second folder that starts as a copy – then add `--run rework` to every command:

```powershell
spike copy-run --project <project> --run rework            # optional: second folder, copy of the first
spike rework   --project <project> --run rework            # no model: pieces of rework, and an estimate
spike capture  --project <project> --run rework --rework   # 10 pull requests; then again with --all
spike report   --project <project> --run rework            # look at "Changed after the review" in the review view
spike replay   --project <project> --run rework --rework   # adds two runs with the new knowledge; add --all for the rest
spike score    --project <project> --run rework
spike report   --project <project> --run rework
```

If you ran `collect` with `--from`, `--to` or `--reviewers`, pass the same to `rework`. The overview then shows two kinds of places, each for
every run: comments that led to the rework asked for, and rework nobody commented. "All knowledge" and "Knowledge from before" are the first step
alone; "+ rework" is with the second.

**Your check in the review view:** blue is how the people decided – the comment with "What was changed afterwards", or "Changed after the
review" where nobody commented. White is what the review of the chosen run says. Compare the two.

## Where git reads from

Nothing is cloned for the spike. It reads through YAAR, from the repository cache YAAR's reviews use; only commits that are missing are fetched.
`check` says whether that cache exists. If YAAR never read the repository on this computer, or you want your own clone to be used:

```powershell
spike check --project <project> --repo C:\src\my-clone                 # remembered for this folder
spike check --project <project> --repo C:\src\my-clone --no-fetch      # never asks the server for commits
```

Then only single commits your clone lacks are fetched, as objects: no branch, no tag and no file of yours changes. With `--no-fetch` a pull
request whose commits you do not have counts as "cannot tell".

## What you get

`check` and `report` print the folder; normally it is `%LOCALAPPDATA%\yaar\spike-knowledge\<project>\`.

| File | For |
|---|---|
| `overview.html` | Start here: hits without knowledge, with all of it, with the knowledge from before; cost; a link per pull request |
| `review\<pull request>.html` | Like a code review: the code, the comments of the people, the findings at their lines with "generalised from pull request N" and the number of evidences |
| `check.html` | Mark entries and samples. "Save marks" puts `marks.json` into Downloads; then run `marks` and `report` |
| `results.json` | The same data for questions in OpenCode |
| `report-public.md` | Numbers only; the one file that may go into `docs/spikes/project-knowledge.md` |

Everything except `report-public.md` holds real code and comments. Keep it on the computer. When you let an agent read `results.json`, its model
gets that code; use only one that is allowed to see it.

## Reading the hits

The table of the overview has two counts side by side. **Places** are single comments. **Decisions** count the comments of one pull request
that gave the same entry once: ten comments asking for the same thing in ten files are ten places and one decision. Beside each stands
**shown**: how many of them stood in a part of the change the review got to see. What was not shown cannot be found, and that is a matter of
the key words of the entries, not of the model. Read the hits against "shown" first. Both columns come from stored data: `report` alone
brings them, without a model call.

## Good to know

- **Repeating costs nothing.** What is done is not called again; after a stop start the same command again. A run over all knowledge is done again
  when the knowledge grew.
- **Cost.** The program counts tokens and calls. For USD the model needs a price in YAAR (Settings › Models), otherwise it says "no price". What
  GitHub bills for a Copilot call is not known to the program; look at your Copilot usage after the first 10.
- **How a change is reviewed – one way for every pull request, like skills:** the program goes through the changed code, without a model, and
  looks where key words of a decision occur (`terms:` in `knowledge\K-….md`; capture writes them). Only these parts go to the model, with the
  heads of these decisions; it opens a decision in full when its situation fits. The run without knowledge sees the same parts. Nothing is
  skipped for its size. Runs of the first version, which loaded the whole change, are done again this way by the next `replay`.
  Leave out generated code with `--exclude "**/*.Designer.cs,**/*.g.cs"`.
- **Replay takes all pull requests** of the period, for example `replay --from 2026-10-01 --to 2026-12-31 --estimate`. Pull
  requests in which the trusted people decided something are compared with that decision, as before. All others are reviewed too, without
  knowledge and with the knowledge from before; there is nothing to compare with, so the overview lists them apart as "output only" and their
  findings count as unchecked. They must be collected: `collect` with the same `--from` and `--to` adds what is missing, without a model. Before it starts,
  `replay` prints in one line how many pull requests have a comparison and at which step the others drop out. `--compared-only` leaves out
  those without one.
- **Replay of a period:** `replay --from 2026-10-01 --to 2026-10-31` replays only pull requests closed then. The knowledge is not cut by it.
- **Terms that stand everywhere** in a change (a word like "Allowed", a namespace every file imports) select nothing alone; a second term of the
  same entry has to stand in the same part.
- **Your check is the comparison, not marking.** Each review view starts with "Input and output": what the people decided, the entry learned
  from it, and per run whether the review found it. The overview has "Does an entry come back?" and two lists: pull requests the knowledge was
  learned from, and pull requests that were never input. `check.html` and `marks` are optional.
- **"cannot tell"** means the code before a comment was not found, for example after a force push. Above a third, `capture` refuses.
- **Look at five pull requests by hand** after `capture`: is the code in the review view really what the reviewer saw? The program goes by the time
  of the commits, and a commit made before the comment but pushed later misleads it.
- **Another model, or a fresh start:** set `YAAR_KNOWLEDGE_SPIKE` to another folder, or delete the project's folder.
