# Design: add-comment-analysis

Boards: Fat Client "Trainieren · Neue Regeln", web "Train · Neue Regeln · «Find candidates»", "Lernen · zwei Wege".
Concept: project doc "YAAR – Regelfindung als Skill" section 3 and plan "Umsetzungsplan" wave 3. Decisions 66, 117, 118.

## Flow
1. Collect as today (`DiscoveryService.Collect`, no model) → `comments.jsonl` in the local discovery folder.
2. Estimate: tokens of the comments plus the rule index × price of the default model of the project → `CostEstimate`.
   Manager: the button shows it, the click confirms. Web: estimate card with "Start" (decision 112).
3. Read: packages of 50 comments, one model call each through `ModelGateway` with forced JSON. Input per comment: text,
   file extension, whether it was fixed. Input per package: the rule index (ID, title, category, objective, one line
   each). Output per comment: `problem` (one English sentence), `category`, `level` (L1–L4), `rule` (ID or null),
   `kind` (problem, question, praise, noise).
4. Group: a second call per category merges equal problems into candidates with a title; counts per candidate:
   comments, distinct pull requests, fixed. No names, no counts per person (decision 66).
5. Store `candidates.json` next to `comments.jsonl`: candidates with the comment indexes, never names. Kept until the
   next analysis.
6. Choose:
   - "Create N drafts and measure": `RuleTemplateService` writes `rules/<category>/<ID>.md` in English with status
     `draft`; the one to three clearest comments become bad cases in `evaluation/expected-findings.md` (rewritten as
     synthetic code descriptions, not the comment text); `GymService` measures with the cheapest gym model.
   - "Add N as cases": cases for the covering rule; no new rule.
   - "Skip": line in `evaluation/discovery.md` (candidate title and date); a later analysis drops candidates with the
     same title.
7. Nothing reaches the rule repository without a click; in YAAR Web only through "Commit and push" (decision 98).

## Rights
Web: only admins of the project (as Train, decision 102). Manager: everyone who can train.

## Privacy
Comment texts go to the model (decision 117) and stay in the local data folder or the data volume; never into the rule
repository, logs or the protocol. Results name nobody.

## Tests
Fake model returning fixed JSON for synthetic comments under `demo/` (German and English mixed).
