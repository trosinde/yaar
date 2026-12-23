# Spike: project knowledge – Capture and Replay

Change `spike-project-knowledge`. **Status: program written and tested on made-up data; nothing tried on a real project yet.** No product code. Goal: know whether YAAR can capture the implicit
knowledge of trusted reviewers from completed pull requests, whether a model that gets this knowledge remarks the same things as they did –
without rules –, and what both steps cost.

This file holds numbers only. Entries of the knowledge, comments, code, paths, pull request numbers, titles and names stay on the owner's
computer (design D10).

## Start here

The program is in [`spikes/project-knowledge/`](../../spikes/project-knowledge/README.md). The README there says what to install, which commands to
run by hand, and has a text to copy for GitHub Copilot CLI, Claude Code or OpenCode.

## What you look at

Not text files. `report` writes into the local folder `overview.html` (numbers of the three runs, cost, charts, a link per pull request) and one
`review/<pull request>.html` per pull request: the code as in a code review, the findings at their lines, each with the entry it comes from,
"generalised from pull request N", the number of evidences and hit, partly or unchecked. No probability – design D12 says why.
`results.json` holds the same data for further questions in OpenCode. All of it holds real code and stays local.

## No threshold beforehand

Owner, 23.12.2026: the spike shows the numbers, each next to the run without knowledge; what a sensible threshold is, the owner decides when he
has seen them (design D11).

## Questions

| # | Question | Answer |
|---|---|---|
| 1 | How many completed pull requests of the period had a thread of a trusted reviewer at a code line? | open |
| 2 | In how many of these threads could the code before the comment and the rework be found ("cannot tell" apart)? | open |
| 3 | How many threads led to the rework asked for (target places)? | open |
| 4 | How many entries did capture write, and how many did the owner call right, wrong, too local (trial of 10)? | open |
| 5 | In how many entries is the reason missing because no comment gave one? | open |
| 6 | How often did capture confirm, replace or contradict an entry instead of writing a new one? | open |
| 7 | Hits without knowledge, with all knowledge, with the knowledge from before – all pull requests and second half? | open |
| 8 | Hits without and with knowledge on pull requests of another period? | open |
| 9 | Unchecked findings per run, and the shares a trusted person called justified, wrong, does not matter in the sample of 20? | open |
| 10 | Did the judge model agree with the owner on what a hit is (sample of 20)? | open |
| 11 | What does capture cost per pull request, on average and in sum, and per new entry? | open |
| 12 | What does a review cost without and with knowledge, per pull request, on average and in sum? | open |
| 13 | What does an extra hit cost? | open |
| 14 | After how many pull requests did new entries become rare? | open |
| 15 | Do wrong findings come mostly from entries with one evidence, and from outside the component of that evidence? | open |
| 16 | How often did two contradicting entries fit one place, so that alternatives were offered? | open |
| 17 | Second step: in how many reviewed pull requests was code reworked where no captured comment stands, and how many of these changes are a decision (design, general)? | open |
| 18 | How many entries did the rework add, how many did it confirm, and how many rest on rework alone? | open |
| 19 | Hits on comments and on rework places, without and with the knowledge from rework? | open |
| 20 | How many pull requests were too large for one call, and what are their hits when reviewed from the knowledge? | open |
| 21 | How many entries are hit at the places they were learned from, and how many never come up? | open |
| 22 | In pull requests the trusted people did not decide on: how many findings without and with knowledge, and how many rest on an entry? | open |

## Numbers

Filled from `report-public.md`. Model ids as the price list names them.

### Capture

| | Pull requests | Calls | Input tokens | Output tokens | USD | Per pull request, USD | Per new entry, USD |
|---|---|---|---|---|---|---|---|
| Trial | open | open | open | open | open | open | open |
| All | open | open | open | open | open | open | open |

### Replay

| Run | Pull requests | Target places | Hits | Partly | Unchecked | Input tokens | Output tokens | USD | Per pull request, USD |
|---|---|---|---|---|---|---|---|---|---|
| none | open | open | open | open | open | open | open | open | open |
| all | open | open | open | open | open | open | open | open | open |
| before | open | open | open | open | open | open | open | open | open |
| before, second half | open | open | open | open | open | open | open | open | open |
| other period, none | open | open | open | open | open | open | open | open | open |
| other period, all | open | open | open | open | open | open | open | open | open |

### Rework (second step, design D13)

| Run | Pull requests | Target places | Hits | Rework places | Rework hits | USD |
|---|---|---|---|---|---|---|
| none | open | open | open | open | open | open |
| before | open | open | open | open | open | open |
| before-rework | open | open | open | open | open | open |
| all-rework | open | open | open | open | open | open |

### One evidence or several (run "before")

| Entry the finding rests on | Findings | Hits | In the sample: justified | wrong | does not matter |
|---|---|---|---|---|---|
| one evidence, same component | open | open | open | open | open |
| one evidence, other component | open | open | open | open | open |
| several evidence | open | open | open | open | open |
| no entry | open | open | open | open | open |

### Cost of measuring (would not exist in operation)

| Step | Calls | Input tokens | Output tokens | USD |
|---|---|---|---|---|
| judge | open | open | open | open |
| targets | open | open | open | open |

## Result

Go or no-go, decided by the owner from the numbers (design D11): open.

Decision text for `docs/decisions.md`: open.
