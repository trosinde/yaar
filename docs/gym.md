# Gym: measuring a rule

Before a rule reviews real pull requests, the gym measures whether it finds what it should.

```text
yaar gym measure <root> <rule-id> [--models <id,id>] [--runs <n>] [--parallel <n>] [--models-file <file>] [--cache <dir>]
```

`<root>` is the rule repository. Exit code 0 when at least one model passes gate 1, 1 otherwise, 2 for usage errors.

## Cheapest model first

By default `gym measure` saves money:

- **Ladder**: models run one after the other, cheapest first (input plus output price; models without price last). As
  soon as one passes gate 1 and gate 2, the more expensive ones are not measured (`not measured: cheaper model …
  passed`).
- **Early stop**: a model stops when its result can no longer pass – a bad case already below the hits gate 1 needs, or
  a finding on a good case (gate 2). The view and the result file say why (`stopped early: …`). A model that can still
  pass always runs all its runs.

`--all` measures every model with every run, e.g. to compare models.

## Showing a result again

```text
yaar gym show <root> <rule-id> [--list]
```

prints the last measurement as one table from its result file, without any model call: one row per model with the
boxes per case, total percent, gate 1, cost in USD and mean time, then the total cost and the proposal. A cost the
measurement could not compute (no price then) is computed from today's prices in the model settings and marked `≈`.
`--list` lists every measurement of the rule, newest first, with date, proposal and percent per model. The skill
`yaar-gym-results` does this for "show the gym results of API-001".

## Progress and several measurements

`gym measure` prints one line per model call while it runs, e.g.
`[7/40] model-a · bad: exception swallowed · run 3/5 · hit · 2.1 s · about 2 min left`, and the view at the end.
Each measurement also writes a status file (`%LOCALAPPDATA%\yaar\gym-runs`, or `YAAR_GYM_RUNS`, or `--runs-dir`).

```text
yaar gym status [<root>]
```

shows running measurements and those of the last day: rule, progress, start, time left, state (running, finished,
failed, stopped) and proposal. At most 3 measurements run at the same time on one computer (`--max-measurements <n>`
on `gym measure` changes it); a fourth one, or the same rule twice, is refused before any model call.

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

### Feedback from reviews: `evaluation/feedback/<rule-id>/`

A finding marked wrong and a missed problem become pull request cases in a file of their own, in the same format, named
`pr<id>-<hash>.md`. So several people never change the same file. Two more fields, only for people and the skills:

- `finding` – what the rule had reported,
- `reason` – why that is wrong, in the words of the reviewer.

The gym measures these cases like the others; the same case from two people counts once. Delete a file to take its case
back.

Unknown fields and text between the fields are ignored. Example: `demo/evaluation/expected-findings.md`.

## Settings in `yaar.json`

```json
{ "gym": { "minBadCases": 1, "minGoodCases": 1, "models": ["cheap-model", "medium-model", "strong-model"] } }
```

- A rule needs at least `minBadCases` bad and `minGoodCases` good cases (default 1 and 1).
- Models measured: `--models`, else `gym.models` plus the rule's own `model`, else only the rule's `model`. Every id
  must be in the catalog (`yaar models list`); an unknown id stops before any call.

## What the model gets

The rule (all sections) and the findings format as system prompt, the change as a unified diff (dry run: every file as
a new file; pull request: `git diff base head`, limited to `applies_to`), and the read tool `read_file`.
A rule whose text names `list_folder` also gets this tool: the names directly in one folder of the commit, at most 200 (a synthetic case lists
only its own files). For all other rules prompt and tools are the same with and without it. The answer
must be `{"findings":[{"file":…,"line":…,"code":…,"message":…,"fix":…}]}`.

### Reference to the code

The prompt ends with what each finding must say: the quoted line (`code`), why this place breaks the rule (`message`) and
the concrete change (`fix`). It wins over the section `## Finding` of a rule, so existing rules need no edit. After the
answer YAAR checks without a model (`CodeReference`):

- the quoted line stands in the file (spaces do not count; the line number follows the quote, the nearest one when the line
  stands there more than once),
- message and fix are there, and one of them names something of the code up to 3 lines around the line.

If something is missing, the same model gets the change again with the list of gaps and sends only these findings once more
(`RuleCall`, exactly one second call). Their number never changes: a correction with another number of findings, about another
file or without improvement is ignored, and a failed second call costs no finding. Tokens, cost and time hold both calls.
A failed run holds the tokens it used too.
Gate 1 and gate 2 count as before, by file and line. The result file says `corrected` per run and `codeFound` per finding,
never the code itself.

`promptVersion` in the result file is the version of the prompt. Results of an older version are offered for measuring again
(`yaar rules list`: `measure again (older prompt)`); they do not block a release.

## Gate 1 and view

Each case runs `--runs` times (default 5) per model, at most `--parallel` calls at a time (default 4). A model passes
gate 1 when every bad case is hit in at least 4 of 5 runs (`ceil(0.8 × runs)`). Good cases are shown; a finding there
is a false positive (gate 2 comes with `add-gym-release`). A wrong or invalid answer is a miss. A call that cannot reach the model
(network, time-out, error status, Copilot error) is retried twice when that may help, then shown as `×` "not run" with
its cause: it is neither hit nor miss, and the model is "incomplete" – no proposal, no release, measure again. The cheapest model
that passes is proposed.

```text
DEMO-001 No silent catch · 3 cases (dry run only) · 5 runs
model-a   bad: exception swallowed  ■■■■■  good: exception logged  ■■■■■  …  100 %  gate 1 passed  0.026 USD  1.2 s
model-b   bad: exception swallowed  ■■□□□  good: exception logged  ■■■■■  …   80 %  gate 1 failed  0.004 USD  0.8 s
Proposal: model-a
Result: evaluation/results/DEMO-001/20261217-083000.json
```

The result file holds every run with hit, findings, tokens, cost and time. Commit it with the rule when releasing.

## Release

```text
yaar gym classify <root> <rule-id> [--model <id>] [--models-file <file>]
yaar gym release <root> <rule-id> [--status draft|observe|released] [--model <id>] [--level <id>] [--severity <s>] [--reason <text>] [--no-commit]
yaar gym add-case <root> <rule-id> --name <name> --expect finding|clean --file <path> --from <local file> [--line <n>]
```

- **classify** proposes level and severity: it compares the rule with the definitions and examples in `yaar.json`
  (`levels[].definition`, `levels[].examples`, `severities[]`; built-in texts otherwise) and with the up to five most
  similar `observe` or `released` rules (shared tags, then same category). One model call.
- **release** reads the newest result file. Gate 1: every bad case hit in 4 of 5 runs. Gate 2: no finding on any good
  case. The model is `--model` or the result's proposal. It writes `status` (default `observe`), `model`, and, if given,
  `level` and `severity` into the rule file, changes nothing else, and commits rule file and result file in the rule
  repository (`Release DEMO-001 as observe with model-b (gate 1 5/5, gate 2 0 false positives)`). It refuses when a gate
  fails, the measurement is older than the rule text or the cases, or other changes are staged. It never pushes.
  Changing only status, model, level or severity (for example the release itself) does not make a measurement old, so
  `observe` → `released` needs no new measurement.
- **Back to observe**: `--status observe` on a `released` rule always works, without measurement and gates; it only
  sets the status (and level or severity, if given) and commits `Demote <id> to observe`.
- **Back to draft**: `--status draft` does the same for an `observe` or `released` rule. The skill `yaar-rule-check` uses it for
  a rule that cannot work as it is written. `--reason "<text>"` goes into the commit message, `Demote DEMO-001 to draft: <text>`; it works for
  every step back, not for a release.
- **add-case** appends a dry-run case, e.g. a false positive from a review as a new good case.

The skill `skills/yaar-gym/SKILL.md` walks through measure, improve, classify and release in OpenCode or Copilot CLI;
copy it into the skill folder of the tool.
