# The gym: measure and release

The gym answers one question: **does this rule find what it should – and only that – reliably, and with which model
is it cheapest?** Language models do not answer the same way every time, so the gym runs each example several times.

## 1. Test cases

Each rule needs at least one **bad** case (the rule must find something) and one **good** case (the rule must stay
quiet). They live in `evaluation/expected-findings.md` of the rule repository. You rarely write them by hand:

- improving a rule on a pull request creates them ([chapter 6](06-improve.md)),
- from a local file: `yade gym add-case --project demo DEMO-001 --name "bad: exception swallowed" --expect finding --file src/OrderWorker.cs --from .\sample.cs --line 11`.

The table of rules shows how many cases each rule has (`Cases bad / good`). Format details: [gym.md](../gym.md).

## 2. Measure

Ask your assistant "measure DEMO-001 in demo", or:

```text
yade gym measure --project demo DEMO-001
```

```text
DEMO-001 Catch blocks do not swallow exceptions · 3 cases · 5 runs · 2 models = up to 30 calls
Cheapest model first; the next only if it fails. A model stops as soon as it cannot pass any more (--all measures everything).
[1/15] model-b · bad: exception swallowed · run 1/5 · hit · 0.9 s · about 1 min left
[2/15] model-b · bad: exception swallowed · run 2/5 · hit · 0.8 s · about 1 min left
...
model-b   bad: exception swallowed ■■■■■  good: exception logged ■■■■■  good: rethrow ■■■■■  100 %  gate 1 passed  0.004 USD  0.8 s
model-a   not measured: cheaper model model-b passed
Proposal: model-b
Result: evaluation/results/DEMO-001/20261218-083000.json
```

How to read it:

- **■** = the run did what it should (bad case found, good case clean), **□** = it did not.
- **×** = the run could not ask the model (network, time-out, error of the model source). YADE already tried three
  times. Such runs do not count for or against the rule; the model is shown as `incomplete` and cannot be proposed or
  released. Measure again when the connection is back. The cause is listed below the table.
- **Gate 1 passed**: every bad case was found in at least 4 of 5 runs.
- A finding on a good case is a **false positive**; release refuses the model then (gate 2).
- **Cheapest model first**: once a cheap model passes, the expensive ones are skipped. A model that can no longer pass
  is stopped early, and the result says why (`stopped early: …`). `--all` measures every model completely, for
  example to compare models.

Several measurements can run at the same time (up to 3 on one computer). `yade gym status` shows what is running, how
far it is and how long it will take.

## 3. Look at results again

```text
yade gym show --project demo DEMO-001          the last measurement as a table, with cost per model
yade gym show --project demo DEMO-001 --list   all measurements of the rule, newest first
```

No model is called. Ask your assistant "show the gym results of DEMO-001".

## 4. Release

```text
yade gym classify --project demo DEMO-001     proposes level and severity (one model call)
yade gym release --project demo DEMO-001 --severity major
```

Release checks both gates on the newest measurement, writes status `observe`, the model and – if given – level and
severity into the rule file, and makes a local commit in the rule repository:

```text
Release DEMO-001 as observe with model-b (gate 1 5/5, gate 2 0 false positives)
```

**Push the rule repository yourself** (`git push`), so the others get the rule.

Release refuses when:

| Message | Meaning | What to do |
|---|---|---|
| `gate 1 failed: …` | a bad case was found too rarely | improve the rule text, measure again |
| `gate 2 failed: …` | the model reported a finding on a good case | improve the rule (Do not flag), measure again |
| `measurement is older than …; measure again` | rule text or cases changed after the measurement | measure again |
| other changes are staged | your rule folder has staged changes | commit or unstage them first |

## 5. From observe to released – and back

A rule in `observe` runs in every review, but you decide each comment. When it held up on real pull requests:

```text
yade gym release --project demo DEMO-001 --status released
```

`released` needs a synthetic bad and good case with code: they become the rule's `## Examples` (chapter 5). No new measurement is needed: changing only status, model, level or severity does not make a measurement old.

If a released rule causes trouble, put it back to observe at once – always possible, no measurement, no gates:

```text
yade gym release --project demo DEMO-001 --status observe
```

The commit is `Demote DEMO-001 to observe`. Then improve it on the pull request where it went wrong.

The skill `yade-gym` walks through measure, improve, classify and release step by step.

## 6. Many rules in one go

Ask your assistant "work through the untested rules of demo". The skill `yade-gym-batch` takes every rule whose
**Next** is `measure` in `yade rules list --project demo`, asks you **once** for the whole batch, and then for each
rule: measures it, and if a model passed, releases it as `observe` with that model (a local commit each) and goes on
to the next rule. After every rule you see its gym table (boxes per case, total, gate 1, cost, time), also when it
did not pass – then with the reason and what would help. Rules where no model passed stay as they are; at the end you
get one table with the result per rule.
Improve those with `yade-gym`, and push the rule repository yourself.

## 7. Improve a rule that does not pass

Ask your assistant "DEMO-001 does not pass, improve it". The skill `yade-gym-improve` checks in this order and stops at
the first that applies:

1. **Overlap**: another rule finds the same problem – merge the two or retire one instead of tuning.
2. **Too specific or too general**: it names the run that shows it and proposes a change to the rule text as a diff;
   the rule file changes only after you agree.
3. **The case**: when the rule is fine but the case is unclear or alone, it writes synthetic cases with you
   (`yade gym add-case`), one with the problem and where possible a similar one without.

Then it measures again and shows the view before and after; after three rounds without gate 1 you decide. When the
rule has usage statistics from reviews (`yade stats show`), a rule that never finds anything is a candidate to retire.
Each round gets one line in `evaluation/results/<rule-id>/improvements.md`, so nothing is tried twice. Release stays
with `yade-gym`.
