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

Never open or print the files in the local folder of the program: they hold real code and comments. The output of the commands is enough.
Never post anything, never commit or push, never use --unclear without asking me.
```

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

## Good to know

- **Repeating costs nothing.** What is done is not called again; after a stop start the same command again. A run over all knowledge is done again
  when the knowledge grew.
- **Cost.** The program counts tokens and calls. For USD the model needs a price in YAAR (Settings › Models), otherwise it says "no price". What
  GitHub bills for a Copilot call is not known to the program; look at your Copilot usage after the first 10.
- **Large pull requests** above 60 000 tokens are skipped; change it with `--max-diff-tokens`. Leave out generated code with
  `--exclude "**/*.Designer.cs,**/*.g.cs"`.
- **"cannot tell"** means the code before a comment was not found, for example after a force push. Above a third, `capture` refuses.
- **Look at five pull requests by hand** after `capture`: is the code in the review view really what the reviewer saw? The program goes by the time
  of the commits, and a commit made before the comment but pushed later misleads it.
- **Another model, or a fresh start:** set `YAAR_KNOWLEDGE_SPIKE` to another folder, or delete the project's folder.
