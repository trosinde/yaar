# Spike: project knowledge – Capture and Replay

Change `spike-project-knowledge`. **Status: planned, nothing tried yet.** No product code. Goal: know whether YAAR can capture the implicit
knowledge of trusted reviewers from completed pull requests, whether a model that gets this knowledge remarks the same things as they did –
without rules –, and what both steps cost.

This file holds numbers only. Entries of the knowledge, comments, code, paths, pull request numbers, titles and names stay on the owner's
computer (design D10).

## Start here

In a local clone on the branch `spike-project-knowledge`, give this to Claude Code or OpenCode:

```text
Read CLAUDE.md, openspec/changes/spike-project-knowledge (proposal, design, tasks, specs) and docs/spikes/project-knowledge.md.
Work through the tasks in order on this Windows computer. Do not change anything under src/. Section 1 uses built-in synthetic data only.
From section 2 on you read a real project: write everything below %LOCALAPPDATA%\yaar\spike-knowledge only, never into this repository,
never print or store a key, never post to a pull request, never write to the rule repository or the product repository.
Stop after every task that says "owner" and wait for my answer. Before a step that calls a model, show me the estimate and wait for my yes.
Commit and push to this branch only the program under spikes/project-knowledge and, at the end, the numbers in this file.
```

## Thresholds, written before replay runs

Proposal of the plan: hits of "before" at least twice the hits of "none" in the second half, and fewer additional other remarks than
additional hits. The owner's own numbers:

| Threshold | Value |
|---|---|
| Hits "before" against hits "none" | open |
| Additional other remarks against additional hits | open |
| Highest acceptable cost per extra hit, USD | open |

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
| 9 | Other remarks per run, and the share the owner called wrong in the sample? | open |
| 10 | Did the judge model agree with the owner on what a hit is (sample of 20)? | open |
| 11 | What does capture cost per pull request, on average and in sum, and per new entry? | open |
| 12 | What does a review cost without and with knowledge, per pull request, on average and in sum? | open |
| 13 | What does an extra hit cost? | open |
| 14 | After how many pull requests did new entries become rare? | open |

## Numbers

Filled from `report-public.md`. Model ids as the price list names them.

### Capture

| | Pull requests | Calls | Input tokens | Output tokens | USD | Per pull request, USD | Per new entry, USD |
|---|---|---|---|---|---|---|---|
| Trial | open | open | open | open | open | open | open |
| All | open | open | open | open | open | open | open |

### Replay

| Run | Pull requests | Target places | Hits | Partly | Other remarks | Input tokens | Output tokens | USD | Per pull request, USD |
|---|---|---|---|---|---|---|---|---|---|
| none | open | open | open | open | open | open | open | open | open |
| all | open | open | open | open | open | open | open | open | open |
| before | open | open | open | open | open | open | open | open | open |
| before, second half | open | open | open | open | open | open | open | open | open |
| other period, none | open | open | open | open | open | open | open | open | open |
| other period, all | open | open | open | open | open | open | open | open | open |

### Cost of measuring (would not exist in operation)

| Step | Calls | Input tokens | Output tokens | USD |
|---|---|---|---|---|
| judge | open | open | open | open |
| targets | open | open | open | open |

## Result

Go or no-go by design D11: open.

Decision text for `docs/decisions.md`: open.
