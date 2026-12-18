# Rules

## See your rules

```text
yade rules list --project demo
```

Ask your assistant: "show the rules of demo" or "which rules are active in demo?". YADE prints one table, sorted
by category:

```text
+---+----------+-----------+---------------------------+---------+-----------+-------+----------+------------------+--------------------------------+-------------------------+
| # | Rule     | Category  | Title                     | Status  | In review | Level | Severity | Cases bad / good | Measured                       | Next                    |
+---+----------+-----------+---------------------------+---------+-----------+-------+----------+------------------+--------------------------------+-------------------------+
| 1 | DEMO-001 | code      | No silent catch           | draft   | no        | L2    | major    | 1 / 2            | 2026-12-18 ✗ bad 0/1, good 2/2 | measure                 |
| 2 | DEMO-003 | resources | Dispose disposable fields | observe | yes       | L3    | critical | 2 / 1            | 2026-12-17 ✓ model-b           | release when it held up |
+---+----------+-----------+---------------------------+---------+-----------+-------+----------+------------------+--------------------------------+-------------------------+
```

| Column | Meaning |
|---|---|
| # | Number to pick a rule ("improve rule 2") |
| Category | Folder of the rule below `rules/` |
| Status | `draft`, `observe`, `released`, `deprecated` |
| In review | `yes` when the rule runs in a review: switched on and `observe` or `released` |
| Level | How demanding the rule is: `L1` mechanical, `L2` convention, `L3` design, `L4` systemic (the levels of `yade.json`) |
| Severity | `critical`, `major`, `minor` |
| Cases bad / good | How many test cases the gym has for the rule |
| Measured | Date of the last measurement; `✓` and the model that passed, or `✗` and how many bad cases were found and good cases stayed clean; `-` not measured yet |
| Next | What to do next: `add cases`, `measure`, `release when it held up`, or `active` |

`--active` shows only the rules in review.

## What a rule looks like

A rule is a Markdown file `rules/<category>/<name>.md` in the rule repository: a short header with id, title, status,
model, level, severity and the files it applies to, then sections such as Objective, Instructions, Pass when, Fail when
and Do not flag. The full format: [rules.md](../rules.md).

You write and change the text of a rule like any other file. Status, model, level and severity are set by YADE when
you release a rule (see [The gym](07-gym.md)), not by hand.
