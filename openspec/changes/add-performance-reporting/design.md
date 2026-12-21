# Design: add-performance-reporting

## Data
- `UsageEntry` gets `Seconds` (wall time of the rule's model calls, retries included); `UsageRecord` gets `Seconds`
  (whole run) and, in YAAR Web, `QueueSeconds`. Optional fields: records written before this change have none and every
  report says "no time recorded" for them instead of 0.
- No new kind of data: still ids, commits, counts, tokens, cost and now times – no code, no text, no names.

## Numbers
- Per period (day, week, month, year): reviews, reviewed pull requests, completed pull requests (review coverage).
- Per rule: runs, mean and longest seconds, share of total run time, cost per review (only priced calls; "+ n calls
  without price" as on the cost page), findings, share marked wrong (shared triage), date of the last finding.
- Removal candidate: no finding in the last N reviews of the rule, or ≥ X % of its decided findings marked wrong with at
  least 10 decisions. Expensive: top Y % of the rules by cost per review or by mean time. Defaults N = 50, X = 50 %,
  Y = 10 %, stored in `yaar.json` of the project.

## Views
- Project: drawn first on the Fat Client and Web design canvases (section 7 "Planned screens"), then built in both
  clients from the same service.
- Server: YAAR Web only (the manager has no server). Sorted by total run time, link to the project's view.

## To decide when built
- Whether the manager shows a performance page for local runs only or also for the pipeline's records (likely both,
  like the cost page).
