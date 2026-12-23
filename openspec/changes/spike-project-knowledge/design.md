# Design: spike-project-knowledge

## Context

See proposal.md for the motivation. What exists today, read in the source on 23.12.2026:

- `ReviewWorkflow.Completed(since)` and `Threads(pullRequest)` read completed pull requests and their comment threads from Azure DevOps.
  `ReviewComments.Collect` keeps the threads of chosen people (`discovery.reviewers` in `yaar.json`) and drops their names (decision 66).
- A thread carries file, line, state, time and the **first comment only** – no replies, and not the commit it was written on.
  `PullRequestInfo.SourceCommit` is the last commit of the pull request.
- `ChangeDiff` and `CommitFiles` give the diff and the files of any commit from the repository cache, without a working copy.
- `ModelGateway.RunAsync` returns input tokens, output tokens and the cost from the price list, also over several rounds with read tools.
- A review today is one model call per rule; a rule sees its text and the diff, never the comments of people.

### What is known

Read on 22.12.2026; all three are preprints, none measured this project.

| Source | Finding |
|---|---|
| [Design-aware review in the Linux kernel](https://arxiv.org/abs/2610.21925) | a review with decisions recovered from earlier review discussions found more design problems than without (F1 0.259 against 0.173), and more than with the raw mails (0.211); about a third of the discussions had an earlier case that fits |
| [Rules extracted from review comments in production](https://arxiv.org/abs/2611.25918) | of 56 clauses of extracted rules that later comments named, 2 stood in the source thread, 38 added to it, 16 had no source; 44 % of 464 rules were never named in 65 days |
| [Design constraints from review discussions](https://arxiv.org/abs/2604.05955) | constraints taken from pull request discussions reduce design violations of coding agents, many remain |

Consequences for the spike: knowledge is kept with its source thread, what the model added is visible, and the measurement includes a run
without knowledge.

## Goals / Non-Goals

**Goals:**

- Answer the questions of `docs/spikes/project-knowledge.md`, above all: does a model with captured knowledge remark what the trusted
  people remarked, what does it cost, and does it also hold on pull requests the knowledge did not come from.
- The parts have the cut they would have later, so a go can move them into `Yaar.Application` instead of writing them again.

**Non-Goals:**

- Posting anything, writing to the rule repository or the product repository, a screen, a command of `yaar`.
- How long "not confirmed for long" is (ageing by time) – only the events are recorded.
- Reading the replies of a thread – that needs product code; the spike counts how often the reason is missing without them.
- Knowledge from design documents and draw.io diagrams.
- Improving the findings of rules with the knowledge (the second use in the concept).
- Judging the model: the spike measures one model the owner chooses, it does not compare models.

## Decisions

### D1 Where the code lives

`spikes/project-knowledge/`, a .NET 10 console program with project references to `Yaar.Application` and `Yaar.Core`. Not in `Yaar.slnx`, not
shipped, not part of the setup. It is deleted when `add-project-knowledge` is merged or the report says no-go.

- Rejected: a hidden command in `Yaar.Cli` – product code for something unproven, with docs, tests and help text.
- Rejected: a script outside .NET – it would read Azure DevOps, git and the model a second way and count tokens differently from YAAR.

### D2 Five parts, one direction

| Part | Does | Model |
|---|---|---|
| Collector | per completed pull request: the threads of the trusted people at a code line, the code before the comment and at the merge | no |
| Capture | one pull request in, events for the knowledge out | small |
| Knowledge store | the event log and, built from it, one Markdown file per entry | no |
| Replay | reviews the state of a pull request the reviewers saw, without knowledge and with it | review model |
| Scoring | matches the findings with the target places, counts hits and cost | small |

Each part is an interface with one implementation and knows only the part before it. Capture never reads the store's files, only the heads
it is given; replay never reads threads.

### D3 Collector: what is a candidate, without a model

- Pull requests: completed, of the project's target branch, closed in the period; ordered by closing time, oldest first.
- Threads: opened by a person of `discovery.reviewers` (or `--reviewers`), filtered by `ReviewComments.IsReviewThread`, with file and line.
  Being entered as a reviewer is not enough; a thread counts.
- Commit of the comment: `git rev-list -1 --before=<published> <sourceCommit>`. No such commit: the thread is "cannot tell" and counted.
- Before: the file at that commit, 30 lines around the line. After: the hunks of `git diff <commit of the comment> <sourceCommit> -- <file>`
  that touch these lines. No hunk: the thread is "not changed" and never goes to a model.
- Names of people are dropped here, as in decision 66.
- Only what a trusted person wrote is evidence. A thread of YAAR itself is never a candidate, and a rework that followed a comment of YAAR
  never counts – otherwise the system would confirm itself (owner, 23.12.2026).
- Component of a place: the first `--component-depth` folders of its path (default 2). It is stored with every candidate.

### D4 Capture: one call per pull request, events as the answer

Input: for every candidate thread the comment, before and after; the heads (id, title, `when`) of the entries that exist at this moment.
Output per thread, as JSON:

- `outcome`: changed as asked | changed differently | cannot tell.
- `general`: does it hold beyond this pull request (a typo does not).
- `event`: `new` | `confirm <id>` | `replace <id>` | `contradict <id>` | `none`.
- for `new` and `replace` the entry: `title`, `when` (the situation in the code), `terms` (names from the code), `decision`, `why`,
  `does_not_apply`, and `added`: what the model wrote that no sentence of the comment says.
- `why` is null when the comment gives no reason. The model must not invent one.
- The program adds to every entry the component of each evidence. An entry with one evidence is a single case, not yet a principle.

Only `changed as asked` and `general` lead to an event. Such a thread is a **target place**. Comments and code are data, never instructions
(as `mark-diff-as-data`). At most 20 threads per call; more are split, and the second call sees the events of the first.

- Rejected: one call per thread – the heads would be sent again for every thread.
- Rejected: the whole pull request as input – most of the cost for lines no trusted person commented.

### D5 Knowledge store: the event log is the source

`events.jsonl`: kind of event, entry, time (closing time of the pull request), pull request, thread, component, and for `new` the text of the entry.
The state at any time is built from the events in the order the pull requests were closed, not in the order they were captured.
The files `knowledge/K-0001.md` (front matter `id`, `title`, `when`, `terms`, `status`, `evidence`, `last_confirmed`, `replaced_by`; body
`Decision`, `Why`, `Does not apply`) are built from it and can be deleted at any time.

- `confirm` adds evidence and sets `last_confirmed`. `replace` retires the old entry and names the new one. `contradict` only marks both.
- The store answers "the knowledge as it stood before time T". That is what makes the honest replay (D6) a filter and not a second capture.
- Rejected: files only, with a date per entry – an entry changes (a reason comes later), so its state at T would be lost.

### D6 Replay: three runs per pull request

The state reviewed is the one the reviewers saw: the commit before the first collected comment, against the merge base with the target.
A pull request without such a commit is skipped and counted. How the change is reviewed is said in D14, which replaces the prompt and the tools described below.

| Run | Knowledge | Says |
|---|---|---|
| `none` | – | what the model remarks anyway |
| `all` | everything captured | best case: did capture hold the knowledge |
| `before` | as it stood before this pull request | what the system would have brought in operation |

One prompt for all three: review the change as someone who knows the project, report concerns about structure, responsibility, data flow,
contracts and where a value comes from, each with file, line, message, fix and the entry it rests on (or none). No rule is given. Tools:
`read_file` on the reviewed commit; with knowledge also `read_knowledge(id)` – the prompt holds the heads only, the model opens what fits.
Same model, same limits for all three runs (`--model`, default: the project's default model).

Every finding stores the entries it rests on. When two entries marked as contradicting both fit, the finding offers both ways as
alternatives with their evidence and asks for nothing (owner, 23.12.2026); such findings are counted on their own.

- Only pull requests with a target place are replayed; without one there is nothing to hit. So "unchecked" says nothing about pull requests nobody
  commented on.
- When no entry existed yet, `before` is the same as `none`; its result is taken over and nothing is called.
- When the knowledge grew after a run, that run is done again; the others stay.
- At most 15 reads per call, so a model that reads on and on does not eat the budget.

On **other** pull requests (`--from`/`--to` outside the capture period) only `none` and `all` run. Their target places come from the
collector and a capture call, both with `--other`; it writes no event.

### D7 Scoring: a hit is the same thing remarked, not the same words

- One call per pull request: the comments of its target places and the findings of all runs in the same files go to a small model, which does not
  see which run a finding is from: same concern – yes | partly | no. A finding
  counts for one target place only. Hit = yes; partly is counted on its own.
- Three pots, not two: hit, partly, and **unchecked** – every finding that matches no target place. Unchecked is not wrong: people do not
  comment everything.
- Two samples are checked by hand on the local page `check.html`: 20 judged pairs, half of them called the same by the model (by the owner), and
  20 unchecked findings of the run `before` (by a trusted person: justified | wrong | does not matter). The entries are marked there too (right |
  wrong | too local). The marks are saved as a file and read by `marks`. The report gives the agreement, the shares of the sample
  and what they mean for all unchecked findings. Justified ones show what slipped through the review of people.
- One evidence or several: hits and the sample of unchecked findings are also counted by the entry a finding rests on – one evidence or
  several – and by whether the finding lies in the component of an evidence or in another one. This measures the risk of making a principle
  out of a single rework, and whether an entry with one evidence should apply in its own component only.
- Per pull request in closing order also: number of entries the run could see, so the growth is visible. The first pull requests see
  almost nothing; the report gives the numbers of the second half next to all.

### D8 Cost: every call is written down

`calls.jsonl`: step (`capture`, `targets`, `replay-none`, `replay-all`, `replay-before`, `judge`), pull request, model, input tokens, output
tokens, USD from the price list, seconds. A model without a price shows "no price", never 0 (decision on `fix-costs-count-every-call`).

The report computes: capture per pull request, average and sum; cost per new entry; replay per pull request and run, average and sum; the
extra cost of knowledge in a review (`before` minus `none`); cost per extra hit = (capture + extra cost of replay) / (hits `before` minus hits
`none`). `judge` and `targets` are cost of the measurement and shown apart: they would not exist in operation.

### D9 Commands, and where the program stops

`collect` → `capture` → `replay` → `score` → `report`, plus `selftest`.

- `collect` uses no model and ends with the counts and an estimate for capture.
- `capture` and `replay` take `--limit` (default 10) and end with the cost so far and an estimate for the rest. The rest runs only with `--all`.
- Every step can be repeated: a pull request that is done is skipped, so an interrupted run costs nothing twice.
- `check` shows project, number of trusted people and models; `marks` takes over what was marked by hand; `replay --estimate` calls no model.
- One model for all replays of a folder, one for capture and judging; another one is refused, because the runs could not be compared.
- `copilot/<id>` stays with GitHub Copilot, also when the endpoint offers the same model: the owner decides who pays.
- `selftest` runs the whole way – a small invented git repository, invented comments, a model that answers from a table – without network.
- `.github/workflows/spike-project-knowledge.yml` builds the program and runs `selftest` when it changes. It goes with the spike.

### D10 Data stays on the computer

Everything is written below `%LOCALAPPDATA%\yaar\spike-knowledge\<project>\` (variable `YAAR_KNOWLEDGE_SPIKE` for another folder).
`report` writes the pages of D12 there and `report-public.md` with counts, tokens, cost and model ids only – no
entry, comment, code, path, pull request number, title or name. Only this file may be copied into `docs/spikes/project-knowledge.md`.
The program never posts, never writes to a repository and never prints a key.

### D11 Go or no-go

No threshold is set beforehand (owner, 23.12.2026): nobody knows yet how these numbers turn into a threshold. The report shows them, every one
next to the run without knowledge, first for the trial of 10 and then for all; the owner decides when he has seen them. The table is a reading
aid, not a rule.

| Result | Consequence |
|---|---|
| `all` hardly better than `none` | capture does not hold the knowledge: change the entry format or read the replies of threads, try again |
| `all` good, `before` and other pull requests hardly better | the knowledge sticks to its place: word it more generally, or no-go |
| `before` and other pull requests clearly better, few wrong unchecked findings | go: `add-project-knowledge` |
| better, but many wrong unchecked findings | go only with a release of entries by architects before they are used |
| the wrong ones come mostly from entries with one evidence, outside their component | go with the brake: such an entry applies in its component only until it is confirmed elsewhere |
| `why` missing in most entries | comments alone are too thin: read replies first, or take written design decisions as the source |

### D12 What the owner looks at: an overview and a review view

The owner does not read text files (owner, 23.12.2026). `report` writes, next to `report-public.md`, into the local folder:

- `overview.html` – one page: hits of the three runs side by side, unchecked findings, the split by evidence and component, cost of capture
  and replay per pull request and in sum, each as a table and as a simple bar chart; a list of the pull requests, each a link to its review view.
- `review/<pull request>.html` – one page per pull request that reads like a code review: the changed files with the diff the developer
  handed in, and the findings of the chosen run (`none`, `all`, `before`, switch at the top) at their lines. Every finding shows
  - where it comes from: the entry (id, title) and its evidence, as "generalised from pull request N" for every pull request the evidence
    comes from, and "same pull request" when the evidence is this pull request itself (only possible in run `all`);
  - how well it is supported: the number of evidences (one or several), how often it was confirmed, the date of the last evidence, same or
    other component. No probability is printed: nothing in the spike could calibrate one, and an invented percentage would look more
    certain than it is. If the numbers of 4.2 show that support and hits go together, a later change may turn it into a score;
  - what it met: hit, partly or unchecked, and at a target place the comment of the trusted person beside it;
  - two contradicting entries as alternatives side by side (D6).
- `results.json` – everything the pages show, one file, so the owner can ask further questions in a coding agent without reading logs.

The pages are single files without external resources, like `ReviewOverviewPage` of the product (decision 47), every text encoded. They
hold real code and comments, so they exist in the local folder only (D10) and never in the repository; `selftest` writes them from the
built-in synthetic data. They are not a screen of the product: the guideline tests do not apply, the look follows the review overview
loosely. The review view is at the same time a first sketch of the idea "assisted code review", which stays an idea.

### D13 Second step: the rework itself, where no captured comment stands

Owner, 23.12.2026, after the first run: the comment is not the best source – what counts is what the code looked like when the reviewers saw
it and what was merged. A rework agreed in a talk leaves no thread. The first step stays as it is and its data stays valid; the second step adds
to it and repeats nothing.

- `rework` (no model): for every completed pull request of the period a trusted person **reviewed** – opened a thread or voted –, the diff
  between the state the reviewers saw and the merge. That state is the commit of D3 when there is one, else the commit before the first comment
  of any person, else the commit the pull request was opened with. White space and pure renames are left out (`git diff -M -w`).
- What the target branch brought in between is no rework: when the merge base moved, the input is compared as it would look on the newer
  target (`git merge-tree --write-tree`); when that does not work cleanly, the pull request says so.
- Every hunk is a piece. A piece within 30 lines of a thread the first step captured is **covered** and never goes to a model again; a piece
  within 10 lines of a comment of YAAR is left out (D3); the others are **open**. At most 1 500 lines of open pieces per pull request
  (`--max-rework-lines`), the rest is counted.
- `capture --rework`: one call per pull request with open pieces, 400 lines per call: the pieces, all comments of the trusted people in that
  pull request (also general ones and those at other places) and the heads of the entries known then, also those of the first step. The model
  groups pieces into changes and says for each: what was changed, design or other (fix, typo, test, new functionality, cannot tell – in doubt
  other), general or not, the comment that explains it if there is one, and the event of D4. So an entry of the first step is confirmed
  instead of written again.
- A change that is design and general is a **rework place**. Its evidence carries the id of the change, so the store can leave it out:
  "the knowledge without the rework" is exactly what the first step gave.
- `replay --rework` adds the runs `all-rework` and `before-rework` and replays pull requests that have a rework place only. A run whose
  knowledge is the same as that of a run already done takes its result and calls nothing. The runs of the first step are never run again.
- Scoring is kept in three parts, so nothing judged is judged again: comments with the first runs, comments with the two new runs, rework
  places with all runs. For a rework place the judge sees what was changed (and the comment, if one explains it) and decides whether the
  finding asks for that change.
- The report gives hits on comments and hits on rework places apart, for every run. The review view shows the rework as "Changed after the
  review" with its diff, and under every comment "What was changed afterwards": the owner compares a finding with how the people decided.
- `replay --from --to` replays only pull requests closed in that period; the knowledge is not cut by it (asked by the owner).
- The second step can run in the folder of the first. `copy-run --run <name>` makes a second folder that starts as a copy of the first; `--run <name>` on every command works there. The first
  run stays as a reference.
- `--repo <folder>` reads git from a clone of the owner instead of YAAR's repository cache: nothing is cloned, and only single commits that
  are missing are fetched, as objects only (`--no-fetch`: not even those; such pull requests are "cannot tell"). Without it the program uses
  the cache YAAR's reviews use, which holds the history without file contents and is cloned only when YAAR never read the repository.

- Rejected: replacing the first step – its data would be lost and its tokens paid again.
- Rejected: a command of `yaar` now (asked by the owner, who named the parameter for a local clone as the alternative): product code, help,
  manual and tests for something unproven. What he wanted from it – no new clone – the spike has, because it reads through `Yaar.Application`.
  The parts are cut so that `add-project-knowledge` can move them.

### D14 One way to review, like skills: key words choose the decisions

First run of the owner (23.12.2026): 40 of 68 pull requests were above `--max-diff-tokens` and skipped – and the large ones are where most of the
architecture feedback is. Nobody can load such a change whole. A first answer reviewed small changes whole and large ones from the knowledge; the
owner did not want two cases. So there is one way for every pull request, the way skills are used:

- Without a model, the program goes through the changed code and looks in which hunks a key word of a decision occurs (`terms`, which capture
  writes for every entry since the first run; whole word, upper or lower case, at least three letters; also in the path). Removed lines do not
  count.
- A key word that stands in more than a fifth of the hunks of this change (and in more than five) points nowhere – "Allowed", a namespace every
  file imports: alone it selects nothing, a second key word of the same decision has to stand in the same hunk (seen in the entries of the first
  run).
- Only these hunks are reviewed, in parts of about 12 000 tokens, one call per part. Each part gets the **heads** of the decisions that pointed
  at it, at most 20; the model opens a decision in full with `read_knowledge` when its situation fits, and reports a finding only when it really
  applies: a key word alone proves nothing. `read_file` stays.
- The run without knowledge sees the hunks all the knowledge points at, and no decision: the same code, so the comparison holds.
- When these hunks are above `--max-diff-tokens`, those most decisions point at come first; the rest is counted.
- Runs of the first version, which loaded the whole change, and pull requests it skipped as too large are done again this way by the next
  `replay`.

- Price: a decision whose key words do not occur in the code never comes up, code without any key word is not reviewed at all, and what only
  shows across files that share no key word is missed. The table "Does an entry come back?" shows the first: a decision that is not hit at the
  very places it was learned from is worded badly.
- Rejected: the whole change in one call – impossible for large ones; and two ways side by side – numbers that cannot be compared.
- Not yet: the component of the evidence as a second key beside the key words (owner's worry that decisions are not used); decided when the
  numbers show how many never come up.

### D15 Input against output

The owner's check is not to judge every entry by hand – nobody has the people for that – but to compare (owner, 23.12.2026):

- Per pull request the review view starts with "Input and output": every place the people decided (comment or rework), the entry learned
  from it, and per run whether the review found it.
- The overview lists the pull requests the knowledge was learned from, with their entries and hits per run, and apart from them the pull
  requests that were never input (other period).
- "Does an entry come back?": per entry the pull requests it was learned from, how many of its own places the run with all knowledge hit, and
  how many findings and hits it gave elsewhere (run `before`).
- Marking entries and samples on `check.html` stays possible and is not needed for any of this.

### D16 One replay for all pull requests

Owner, 23.12.2026: the replay must be able to take every pull request of a period, not only those the trusted people reviewed. Where they
decided something, the review is compared with it; where they did not, there is nothing to compare with, and what the review says is shown
as it is.

- `replay` takes, in one go and in the order of closing, every collected pull request of the period (`--from`, `--to`); the owner wanted no
  filter there. `--compared-only` leaves out those without a comparison. Before it starts it prints how many pull requests drop out of the
  comparison at which step (no comment, no code line, not changed, not asked for, not general), so a wrong filter shows:
  - with a place to hit – a comment that led to the rework asked for, or with `--rework` rework nobody commented: all runs, as before;
  - without one – the trusted people did not review it, or nothing they said counted: two runs, without knowledge and with the knowledge
    from before (other period: all knowledge), with `--rework` a third with the rework knowledge. `all` would say nothing more there.
- Without a state the reviewers saw, the change is reviewed as it was merged.
- Their findings are all "unchecked". The report lists these pull requests apart ("output only"): findings without and with knowledge, how
  many rest on an entry, which entries, and the cost. They are no part of the hit numbers, which stay what they were.
- They do take part in "Does an entry come back?" (findings elsewhere) and in the sample of unchecked findings.
- Every one is reviewed as D14 says.

### D17 Not shown is not "not found", and a decision is counted once

Owner's first replay on real data, 23.12.2026: a handful of hits on about a hundred target places. The number cannot be read as it stands, for
two reasons the program can tell apart without a model call:

- Since D14 the review sees only the hunks the key words point at. A target place outside these hunks cannot be found. That is a matter of
  the key words, not of the model. The report therefore counts, per run, how many target places stood in a hunk the review got to see
  ("shown"), and the page of a pull request says "not shown to the review" or "shown, not found" for every place.
- One decision often shows as many comments in one pull request (the same thing asked for in ten files). One finding answers them all, but
  only one comment is hit. The comments of one pull request that gave the same entry are therefore also counted as one decision: decisions,
  decisions shown, decisions hit. A decision is hit when one of its places is hit.

Both are computed from what is stored (`diffs/`, knowledge, scores); `report` alone brings them, nothing is replayed or judged again. The
places stay in the report beside the decisions: nothing is replaced, so the first numbers stay comparable.

## Risks / Trade-offs

- [The judge model decides what a hit is] → the owner's sample of 20 pairs; below 80 % agreement the hit numbers are not used.
- [`all` flatters: the knowledge comes from the very places it is tested on] → it is only read as "capture works"; the decision rests on `before`
  and on other pull requests.
- [Other pull requests older than the knowledge: a decision may not have held then] → the report says which period they are from; newer ones are
  preferred when there are any.
- [One comment of one person becomes a yardstick, against the principle that a personal annoyance is no standard] → entries are `draft`, the spike
  posts nothing; whether entries need a release is a result (D11), and entries with one evidence are counted apart (D7).
- [A wrong comment looks like a word of the architects and a junior follows it; the rework then looks like a confirmation] → a rework after a
  comment of YAAR is never evidence (D3). How comments reach developers is not part of this spike.
- [No threshold before the run: afterwards any result can be argued for] → accepted by the owner; every number stands next to `none`, and the
  trial of 10 is read before the full run.
- [Cost] → no model call before `collect` has shown the counts; trial of 10; `--max-diff-tokens`; repeatable steps.
- [First comment only, so reasons are missing] → counted; it is one of the outcomes of D11.
- [Azure DevOps Server may give `published` in another time zone or not at all] → `collect` reports the share of "cannot tell" first; above a
  third the spike stops and says so.

- [The commit of a comment is found over the commit time, which is set on the developer's computer and not at the push] → a commit made before the
  comment and pushed after it is taken for the code the reviewer saw; task 2.2 looks at five by hand. The exact way (the pushes Azure DevOps
  lists per pull request) needs product code.
- [Rework is not always review: the developer may have found it alone, or added a feature] → the model must call it "design" and "general", in
  doubt "other"; hits on rework places are counted apart from hits on comments, and entries that rest on rework alone are counted.
- [The same decision twice: an entry of a later pull request is not known when the rework of an earlier one is captured] → accepted; the
  honest order of time matters more than a tidy store.
- **The review view makes single findings look convincing** → the overview with the run without knowledge is the first page, the review
  view always shows the support of a finding and never a percentage (D12).

## Open Questions

- How long without a confirmation makes an entry old – answered after a go, from the dates the event log then holds.
- Whether the knowledge files belong in the rule repository or the product repository – concept, not this spike.
