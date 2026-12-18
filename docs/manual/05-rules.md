# Rules

## See your rules

```text
yade rules list --project demo
```

Ask your assistant: "show the rules of demo" or "which rules are active in demo?". YADE prints one table per
category:

```text
code
+---+----------+----------------------------------------+---------+-----------+----------+------------------+-------------------------------------------------+-------------------------+
| # | Rule     | Title                                  | Status  | In review | Severity | Cases bad / good | Last measurement                                | Next                    |
+---+----------+----------------------------------------+---------+-----------+----------+------------------+-------------------------------------------------+-------------------------+
| 1 | DEMO-001 | Catch blocks do not swallow exceptions | draft   | no        | major    | 1 / 2            | -                                               | measure                 |
| 2 | DEMO-003 | Disposable fields are disposed         | observe | yes       | major    | 2 / 1            | 2026-12-17: bad 2/2, good 1/1, proposal model-b | release when it held up |
+---+----------+----------------------------------------+---------+-----------+----------+------------------+-------------------------------------------------+-------------------------+
```

| Column | Meaning |
|---|---|
| # | Number to pick a rule ("improve rule 2") |
| Status | `draft`, `observe`, `released`, `deprecated` |
| In review | `yes` when the rule runs in a review: switched on and `observe` or `released` |
| Severity | `critical`, `major`, `minor` |
| Cases bad / good | How many test cases the gym has for the rule |
| Last measurement | Date, bad cases found and good cases clean, and the proposed model |
| Next | What to do next: `add cases`, `measure`, `release when it held up`, or `active` |

`--active` shows only the rules in review.

## What a rule looks like

A rule is a Markdown file `rules/<category>/<name>.md` in the rule repository: a short header with id, title, status,
model, level, severity and the files it applies to, then sections such as Objective, Instructions, Pass when, Fail when
and Do not flag. The full format: [rules.md](../rules.md).

You write and change the text of a rule like any other file. Status, model, level and severity are set by YADE when
you release a rule (see [The gym](07-gym.md)), not by hand.
