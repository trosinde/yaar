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

## Examples in the rule

Every released rule shows one bad and one good example in its section `## Examples`. YADE copies them from the rule's
synthetic test cases (cases with code, not the ones that point to a real pull request):

```text
yade rules examples --project demo            # all rules
yade rules examples --project demo DEMO-001   # one rule
```

It lists the rules that still lack a synthetic bad or good case. The skill `yade-examples` helps you write them.
`yade gym release` writes the examples too, and refuses `released` without them. The section is only documentation:
the model never sees it.

## A wiki page per rule

```text
yade rules wiki --project demo
```

writes one page per rule into the folder `wiki/` of the rule repository, plus `wiki/README.md` with all rules. Never
edit the pages by hand; change the rule and generate again.

```text
yade rules wiki --project demo --publish
```

also commits the wiki folder (and `yade.json`, nothing else) and pushes the rule branch. When `yade.json` has no
`wiki.pageUrl` yet, YADE asks Azure DevOps for the code wiki of that folder and writes the link template
(`<wiki address>?pagePath=/{category}/{id}`, see [rules.md](../rules.md)); from then on every review comment links its
rule's page. In the manager it is the button **Publish wiki** on the Rules page.

One step stays with you, once per rule repository: in Azure DevOps open Overview → Wiki → **Publish code as wiki**,
choose the rule repository, its branch and the folder `/wiki`
([Microsoft: publish a Git repository to a wiki](https://learn.microsoft.com/en-us/azure/devops/project/wiki/publish-repo-to-wiki)).
Until then `--publish` pushes the pages and says this step is missing; run it again afterwards. A wiki somewhere else:
`--page-url <address with {id}>`. The skill `yade-wiki` does all of this with you.
