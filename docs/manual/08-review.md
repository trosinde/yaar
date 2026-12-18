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

## Later: in the pipeline

Planned (roadmap): released rules run automatically for every pull request in the build pipeline and post their
findings themselves; `observe` rules continue to need you.
