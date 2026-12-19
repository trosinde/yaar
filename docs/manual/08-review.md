# Review pull requests

## 1. Pick a pull request

Ask "which pull requests are open in demo?", or:

```text
yade review prs --project demo
```

Only pull requests into the project's target branch are listed.

## 2. Run the rules

Ask "review pull request 42 in demo", or:

```text
yade review run --project demo --pr 42
```

```text
PR 42 Add order worker (Demo Author) feature -> main
Rules: DEMO-001, DEMO-003
[1] [major | L2] DEMO-001 src/Demo/OrderWorker.cs:11 Exception is swallowed.
    Fix: Log it.
[2] [major | L2] DEMO-003 src/Demo/OrderWorker.cs:5 Field 'timer' is never disposed.
    Fix: Dispose it in Dispose().
2 findings · 0.003 USD · saved …\reviews\…-pr42.json
```

Which rules run:

- by default all rules in `observe` and `released`,
- `--rule DEMO-001`: exactly this rule, whatever its status (for improving it, nothing is posted then),
- `--set <name>`: the `observe` and `released` rules that list this set under `sets:` in their header,
- `--category <name>`: only the rules of one category (folder below `rules/`),
- `--status released` or `--status observe`: only rules with that status.

`--category`, `--status` and `--set` combine; none of them goes together with `--rule`.

Each rule looks only at the files it applies to (`applies_to`); a rule with no such file in the pull request is skipped and costs nothing.

## 3. Go through the findings

The skill `yade-review` shows each finding with its code (`yade review show --project demo --pr 42 --finding 1`) and
asks you:

- **post** – it becomes a comment on that line, under your name:
  `yade review apply --project demo --pr 42 --finding 1,2`

  The comment starts with a coloured mark and severity and level – 🔴 critical, 🟠 major, 🟡 minor – then a short
  description (one or two sentences), the fix and a link to the rule's wiki page (when `wiki.pageUrl` is set,
  chapter 5):

  ```text
  🟠 **[major | L2] DEMO-001 No silent catch**

  The catch block swallows the exception, so a failing order is never noticed.

  **Fix:** Log the exception or rethrow it.

  [Rule DEMO-001 in the wiki](https://…/?pagePath=/code/DEMO-001) · YADE · rules at 0123456789ab
  ```
- **wrong** – it becomes a good test case for the rule, and the rule should be measured again:
  `yade review false-positive --project demo --pr 42 --finding 2`
- **skip** – nothing happens.

`apply` refuses when the pull request got new commits since the review (`pull request changed since the review`): run the review again.

## 4. All open pull requests at once

Ask "run the open pull requests of demo against the code rules, released only". The skill `yade-review-batch` asks
for what you did not say – first the **category** (or all), then the **status** (observe and released, or only one of
them) – lists the open pull requests into the target branch, says how many model calls it can take at most and asks
once. Then it reviews one pull request after the other without asking, one line each, and posts nothing.

At the end one table per rule category, from the saved reviews and without a model call:

```text
yade review overview --project demo --pr 41,42,43,44,45,46
```

```text
Review overview · app · category code · observe + released · 6 pull requests · 3 rules · 0.027 USD · 2026-12-18 15:10

2 pull requests with findings · 1 clean · 1 no rule applies · 1 error · 1 not reviewed

code · 3 rules · 2 findings in 2 pull requests
```

|  | PR | Title | Author | DEMO-001 | DEMO-003 ᵒ | Findings | USD |
|---|---|---|---|---|---|---|---|
| 🔴 | #42 | Add order worker | Demo Author | ✓ | 🔴 1 | 🔴 1 | 0.009 |
| 🟡 | #46 | Payment retry (new) | Demo Author | 🟡 1 (+1 new) | – | 🟡 1 | 0.007 |
|  | Hits |  |  | 1 / 3 | 1 / 2 | 2 in 2 of 6 PRs | 0.027 |

```text
✓ Clean: #41 Fix login timeout
– No rule applies: #45 Bump dependencies
× Error: #44 Refactor parser – DEMO-001: …
Not reviewed: #43
○ Rules without a hit: DEMO-002 0 / 3
```

When more than 8 rules of a category have a hit, the table would be too wide for a chat. Then it names the rules
instead – critical and major ones with their number of findings, minor ones only counted:

|  | PR | Title | Author | Findings | Rules (API-…) |
|---|---|---|---|---|---|
| 🟡 | #42 | Add order worker | Demo Author | 🟡 12 · ⚪ 24 | 🟡 001 ×3, 004 ×3, 007 ×3, 018 ×2, +1 more · ⚪ 10 rules |

Below the tables is a link to the **overview page**, the same result in the browser: every rule is a column, a click on
a number shows the findings, and two switches hide the minor findings or show the full matrix. The page lies on your
computer next to the saved reviews and loads nothing from the network. If your assistant does not open the link, say
"open the overview" or run `yade review overview --project demo --open`.

By default only what needs attention: pull requests with findings as rows, rules with a hit as columns, the most
severe finding of each pull request in front. Clean pull requests, pull requests no rule applies to, errors and rules
without a hit are one line each. `--all` shows every pull request and every rule (in blocks of 8 rules).

`✓` checked, nothing found · `–` no file of the pull request for this rule (no model call) · `🔴` critical, `🟡` major,
`⚪` minor with the number of findings · `×` not run · `ᵒ` rule in `observe` · **Hits**: pull requests with a finding /
pull requests checked · `new`: not in the last overview of the same selection.

Details only when you ask: "show #42", "show #42 DEMO-003", or "go through #42" – then the skill `yade-review`
continues finding by finding (section 3).

## 5. Which rules are used at all

Every review over several rules notes per rule, on your computer: **not applicable** (no changed file matches, no
model call), **checked** without finding, **finding**, or **error**, with tokens and cost. No code and no finding
text. A review of a single rule (`--rule`) is not counted; reviews with `--category`, `--status` or `--set` and the
batch over all open pull requests are. Two commands use these notes:

```text
yade stats collect --project demo     move them into the rule repository, branch yade-stats
yade stats show --project demo        one row per rule in review
```

`collect` needs no input, so a scheduled task (Windows task scheduler) or a pipeline step can run it; it can run as
often as you like and stores nothing twice. It writes only to the branch `yade-stats`, never to your rules or your
working copy. `show` also counts notes that are not collected yet, and from 20 reviews on (`stats.minReviews` in
`yade.json`) it marks rules:

| Mark | Meaning | What you can do |
|---|---|---|
| `never applicable` | no pull request changed a file the rule applies to | check `applies_to`, or switch the rule off |
| `no finding` | the rule was checked every time and never found anything – it only costs tokens | cheaper model, narrower `applies_to`, or switch it off |

`--since 2027-01-15` counts only reviews from that day on, for example after you changed a rule. To switch the
notes off for a rule repository: `"stats": { "enabled": false }` in `yade.json`.

## Later: in the pipeline

Planned (roadmap): released rules run automatically for every pull request in the build pipeline and post their
findings themselves; `observe` rules continue to need you. What you can prepare in Azure DevOps now (pipeline, branch policy, permissions), with links to the Azure DevOps
documentation: [Pull request check in the pipeline](13-pipeline.md).
