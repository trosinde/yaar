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
- `--set <name>`: the `observe` and `released` rules that list this set under `sets:` in their header.

Each rule looks only at the files it applies to (`applies_to`); a rule with no such file in the pull request is skipped and costs nothing.

## 3. Go through the findings

The skill `yade-review` shows each finding with its code (`yade review show --project demo --pr 42 --finding 1`) and
asks you:

- **post** – it becomes a comment on that line, under your name:
  `yade review apply --project demo --pr 42 --finding 1,2`
- **wrong** – it becomes a good test case for the rule, and the rule should be measured again:
  `yade review false-positive --project demo --pr 42 --finding 2`
- **skip** – nothing happens.

`apply` refuses when the pull request got new commits since the review (`pull request changed since the review`): run the review again.

## 4. Which rules are used at all

Every review over several rules notes per rule, on your computer: **not applicable** (no changed file matches, no
model call), **checked** without finding, **finding**, or **error**, with tokens and cost. No code and no finding
text. A review of a single rule (`--rule`) is not counted. Two commands use these notes:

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
findings themselves; `observe` rules continue to need you.
