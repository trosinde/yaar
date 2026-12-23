# Tasks: spike-project-knowledge

On the owner's computer (Windows, a project set up in YAAR with model access and `discovery.reviewers`). Stop and report when a step fails for
good; do not work around. Real data never leaves the local folder (design D10).

## 1. Program without a model

- [x] 1.1 `spikes/project-knowledge/`: console program with the five parts as interfaces (design D2) and the commands of D9; references
  `Yaar.Application` and `Yaar.Core`, not in `Yaar.slnx`. Verify: `dotnet build spikes/project-knowledge` is clean; `git diff --stat origin/main -- src`
  is empty.
- [x] 1.2 Knowledge store: event log, files built from it, "as it stood before T" (D5). Verify: `selftest` – new, confirm, replace and contradict
  give the expected files; an entry with first evidence on day 5 is missing before day 5 and there after; deleting `knowledge/` and building again
  gives the same files.
- [x] 1.3 Arithmetic of scoring and cost (D7, D8). Verify: `selftest` – hits, partly, unchecked, the split by evidence and component, second half, cost per entry and per extra hit
  on built-in numbers; a call without a price prints "no price".
- [x] 1.4 Local folder and `report-public.md` (D10). Verify: `selftest` – `report-public.md` of the built-in data holds no path, no number of a pull
  request and none of the words of the built-in entries; a folder inside a git working copy is refused.
- [ ] 1.5 Overview and review view (D12). Verify: `selftest` writes `overview.html`, one `review/<pull request>.html` per built-in pull request
  and `results.json`; the owner opens them in a browser: findings stand at their lines, each with entry, "generalised from pull request N",
  number of evidences and hit, partly or unchecked; the pages load nothing from the network (no `http` in the files).

## 2. Collect (no model, no cost)

- [ ] 2.1 `collect --project <name> --from <date>` for the last two months (D3). Verify: prints pull requests, threads of the chosen people, with file
  and line, changed, not changed, cannot tell, and an estimate for capture; no name in any file (search the folder for the reviewers' names);
  no thread of YAAR among the candidates.
- [ ] 2.2 Look at five candidates by hand: is "before" the code the comment was written on, is "after" the rework. Verify: owner's yes; more than
  a third "cannot tell" stops the spike (design, risks).

## 3. Capture

- [ ] 3.1 `capture` on 10 pull requests, oldest first (D4). Verify: events written; cost of the 10 and the estimate for the rest printed; the owner
  reads the entries in `knowledge/` and marks on `check.html` (after `report`) how many are right, wrong or too local.
- [ ] 3.2 After the owner's yes: `capture --all`. Verify: every pull request of the period is done or counted as skipped; a second start does no call.

## 4. Replay

- [ ] 4.1 `replay` on 10 pull requests with the three runs (D6), then `score`. Verify: findings of `none`, `all`, `before` stored; hits and cost
  printed with an estimate for the rest, hits also by entries with one evidence and with several and by component (D7); in `before` no finding
  names an entry that is younger than its pull request. `report` writes the overview and the review views of the 10 (D12); the owner looks at
  them before 4.2 (D11).
- [ ] 4.2 After the owner's yes: `replay --all`, `score`. Verify: the two samples are written; the owner marks the judged pairs, a trusted person
  marks the unchecked findings as justified, wrong or does not matter (D7).
- [ ] 4.3 `collect`, `capture`, `replay`, all with `--other`, then `score`, for pull requests of another period (`--from`, `--to`). Verify: the store has no
  new event afterwards; hits of `none` and `all` are in the report.

## 6. Rework (second step, after 4.1 or later; design D13)

- [x] 6.1 `rework`, `capture --rework`, `replay --rework`, three-part scoring, `copy-run`, `--run`, `--repo`. Verify: `selftest` – a vote is
  enough, covered pieces are not read again, the target branch's changes are no rework, the events and runs of the first step are untouched and
  not called again, hits on rework places are counted apart.
- [ ] 6.2 `copy-run --run rework`, then `rework --run rework`. Verify: prints pull requests reviewed, with and without rework, cannot tell, and
  pieces covered, left out and open, with an estimate; the first folder is unchanged (same files, same sizes).
- [ ] 6.3 `capture --rework --run rework` on 10, `report`. Verify: cost and estimate printed; the owner looks at five pull requests in the
  review view: is "Changed after the review" a decision of the review, or the developer's own work?
- [ ] 6.4 After the owner's yes: `capture --rework --all`, `replay --rework`, `score`, `report`, all with `--run rework`. Verify: the report
  gives hits on comments and on rework places for all five runs; no call of the steps `capture`, `replay-none`, `replay-all`, `replay-before` was
  added for pull requests done before.

## 7. One way to review and input against output (design D14, D15)

- [x] 7.1 Replay from the key words of the decisions, for every pull request; "Input and output" per pull request; the two lists of pull requests; "Does an
  entry come back?". Verify: `selftest` – with a limit that makes every change large nothing is skipped, hits are those of the whole review, the run
  without knowledge sees the same parts.
- [ ] 7.2 `replay --estimate`, then `replay` in the folder of the first run. Verify: the pull requests skipped as too large are reviewed now and
  marked "large"; no run of a small pull request is called again; the owner reads "Does an entry come back?" – how many entries are not hit at
  their own places.

## 8. All pull requests in one replay (design D16)

- [x] 8.1 `replay` takes all pull requests (`--compared-only` for the old behaviour) and prints the steps of the comparison. Verify: `selftest` – a pull request no trusted person saw is replayed in two runs, its findings are unchecked and
  name the entry, the hit numbers stay, no earlier run is called again.
- [ ] 8.2 `replay --from <first day of the quarter> --to <last> --estimate`, then with the owner's yes without `--estimate`, `score`,
  `report`. Verify: the overview shows the pull requests with a comparison and, apart, those with output only; the owner opens five of the
  second kind and reads the findings.

## 5. Result

- [ ] 5.1 `report` (reports, overview, review views, `results.json`); copy `report-public.md` into `docs/spikes/project-knowledge.md` and answer every question there, with go or no-go (D11).
  Verify: no cell says "open"; the file holds numbers only (spec, "Data of real pull requests stays on the computer").
- [ ] 5.2 Decision in `docs/decisions.md` with the next free number, confirmed by the owner. Verify: owner's yes.
- [ ] 5.3 After a go: propose `add-project-knowledge`. After a no-go: delete `spikes/project-knowledge/`. Verify: `openspec validate --all --strict`.
- [x] 5.4 Docs: not affected – no product code, nothing users see changes.

## 9. Not shown or not found, and decisions counted once (design D17)

- [x] 9.1 The report counts target places shown to the review and decisions (all, shown, hit) per run; the page of a pull request tells
  "not shown to the review" from "shown, not found". Verify: `selftest` – the counts of the made-up data, and both texts on the page.
  Docs: not affected – the spike is no part of the product; its README names the new columns.
- [ ] 9.2 Owner: `report` on the data of the first replay (no model call), then read the hits against the places shown. Verify: the
  numbers stand in `docs/spikes/project-knowledge.md`.
