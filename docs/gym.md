# Gym: measuring a rule

Before a rule reviews real pull requests, the gym measures whether it finds what it should.

```text
yade gym measure <root> <rule-id> [--models <id,id>] [--runs <n>] [--parallel <n>] [--models-file <file>] [--cache <dir>]
```

`<root>` is the rule repository. Exit code 0 when at least one model passes gate 1, 1 otherwise, 2 for usage errors.

## Test cases: `evaluation/expected-findings.md`

One file per rule repository. One `##` section per rule id, one `###` section per case.

- `expect: finding` – bad case: the rule must report a finding in `file` (within ±3 lines of `line`, if given).
- `expect: clean` – good case: the rule must report nothing.

A **dry-run** case holds synthetic files as code blocks, each after a `- file:` line. It needs no pull request, so a
rule from a free-text description can be measured right away. A **pull request** case names `repo`, `ref`, `base` and
`head` (full commit ids) plus the expected `file` and `line`; the code comes from the repository cache and never into
the rule repository. Real pull requests are optional but an advantage; the result says whether any were used.

````markdown
## DEMO-001

### bad: exception swallowed
- expect: finding
- file: src/Demo/OrderWorker.cs
- line: 11

```csharp
...
```

### bad: pull request 1234
- expect: finding
- repo: https://dev.example.local/org/_git/app
- ref: refs/pull/1234/head
- base: <40 hex>
- head: <40 hex>
- file: src/Orders/Service.cs
- line: 88
````

Unknown fields and text between the fields are ignored. Example: `demo/evaluation/expected-findings.md`.

## Settings in `yade.json`

```json
{ "gym": { "minBadCases": 1, "minGoodCases": 1, "models": ["cheap-model", "medium-model", "strong-model"] } }
```

- A rule needs at least `minBadCases` bad and `minGoodCases` good cases (default 1 and 1).
- Models measured: `--models`, else `gym.models` plus the rule's own `model`, else only the rule's `model`. Every id
  must be in the catalog (`yade models list`); an unknown id stops before any call.

## What the model gets

The rule (all sections) and the findings format as system prompt, the change as a unified diff (dry run: every file as
a new file; pull request: `git diff base head`, limited to `applies_to`), and the read tool `read_file`. The answer
must be `{"findings":[{"file":…,"line":…,"message":…,"fix":…}]}`.

## Gate 1 and view

Each case runs `--runs` times (default 5) per model, at most `--parallel` calls at a time (default 4). A model passes
gate 1 when every bad case is hit in at least 4 of 5 runs (`ceil(0.8 × runs)`). Good cases are shown; a finding there
is a false positive (gate 2 comes with `add-gym-release`). A failed call is a miss and is listed. The cheapest model
that passes is proposed.

```text
DEMO-001 No silent catch · 3 cases (dry run only) · 5 runs
model-a   bad: exception swallowed  ■■■■■  good: exception logged  ■■■■■  …  100 %  gate 1 passed  0.026 USD  1.2 s
model-b   bad: exception swallowed  ■■□□□  good: exception logged  ■■■■■  …   80 %  gate 1 failed  0.004 USD  0.8 s
Proposal: model-a
Result: evaluation/results/DEMO-001/20261217-083000.json
```

The result file holds every run with hit, findings, tokens, cost and time. Commit it with the rule when releasing.
