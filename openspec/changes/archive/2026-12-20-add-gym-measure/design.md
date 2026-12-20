# Design: add-gym-measure

## D1 File `evaluation/expected-findings.md`

One Markdown file per rule repository, readable for people and for YAAR. One `##` section per rule id, one `###`
section per case. Fields as a list `- name: value`. A dry-run case has one or more code blocks, each preceded by
`- file:`; a pull request case has `repo`, `ref`, `base`, `head`.

````markdown
# Expected findings

## DEMO-001

### bad: exception swallowed
- expect: finding
- file: src/Worker.cs
- line: 11

```csharp
...synthetic code...
```

### good: exception logged
- expect: clean
- file: src/Worker.cs

```csharp
...synthetic code...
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

- `expect`: `finding` (bad case) or `clean` (good case). `line` is optional; a finding within ±3 lines counts.
- Errors name file, line and case, as in the rule loader: `evaluation/expected-findings.md:14 case 'bad: ...': missing expect`.
- A rule without a section, or with fewer cases than the minimum, cannot be measured:
  `DEMO-001 needs at least 1 bad and 1 good case (found 1 bad, 0 good)`.
- Minimum in `yaar.json`: `"gym": { "minBadCases": 1, "minGoodCases": 1 }` (defaults 1 and 1).
- Comparison set in `yaar.json`: `"gym": { "models": ["model-a", "model-b", "model-c"] }`, e.g. one cheap, one
  medium, one strong model, so everyone in the team compares the same models.
- If the existing rule repository already uses `expected-findings.md` in another layout, the owner aligns it in
  task 5.2; the parser stays tolerant: unknown fields and sections are ignored.

## D2 What the model sees

- System prompt: the rule (title, objective, instructions, pass, fail, do not flag, finding sections) and the
  findings format (D3). Nothing else.
- User prompt: the change as a unified diff. Dry run: every code block as a new file (all lines added).
  Pull request: `git diff <base> <head>` from the cache clone, limited to `applies_to`.
- Read tool `read_file(path, startLine, endLine)`: dry run reads the case files; pull request reads the cache
  worktree of `head`. Paths outside the working copy are refused.

## D3 Findings format

```json
{ "findings": [ { "file": "src/Worker.cs", "line": 9, "message": "...", "fix": "..." } ] }
```

Parsed by the gateway (fences removed, JSON object required). A finding without `file` counts for no file.
`file` and `line` are what the hit check (D4) and the local review use.

## D4 Run, hit, gate

- Runs: `--runs` (default 5) per case and model.
- Models, first match wins: `--models a,b`; else the set `gym.models` from `yaar.json` plus the rule's own `model`
  (once); else only the rule's `model`. Every id must be in the catalog, otherwise
  `unknown model '<id>'; available: <ids>` before any call.
  At most 4 calls at the same time (`--parallel`).
- Hit, bad case: at least one finding in the expected file (and within ±3 lines if `line` is given).
- Hit, good case: no finding at all. A miss on a good case is a false positive.
- Gate 1 per model: every bad case hit in at least 4 of 5 runs (generally `ceil(0.8 × runs)`).
  Good cases are measured and shown; their gate (gate 2) is decided in change 6.
- A failed call (endpoint error, no JSON) counts as a miss and is listed with its message.
- Proposal: the cheapest model (estimated cost per run) that passes gate 1; none if no model passes.

## D5 Result view and file

```text
DEMO-001 No silent catch · 3 cases (dry run only) · 5 runs
model-a   bad: exception swallowed  ■■■■■  good: exception logged  ■■■■□  ...   90 %  gate 1 passed  0.012 USD  1.4 s
model-b   bad: exception swallowed  ■■□□□  ...                                    60 %  gate 1 failed  0.004 USD  0.9 s
Proposal: model-a
```

Filled box = hit. Percentage = hits over all runs. Cost = sum of the estimated costs, `unknown` without a price.
Time = mean seconds per run. `(dry run only)` or `(n pull requests)` tells whether real pull requests were used.
The same data goes to `evaluation/results/<rule-id>/<yyyyMMdd-HHmmss>.json` (models, cases, every run with hit,
findings, tokens, cost, time). Committing it is change 6.

Exit code 0 when a model passes gate 1, 1 otherwise, 2 for usage errors.

## D6 Tests

Fake endpoint (as in `add-model-access`) with scripted answers per model; pull request cases on a local `file://`
repository through the real repository cache. No network.
