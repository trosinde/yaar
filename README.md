<div align="center">

# YADE – Yet Another Digital Expert

**Your team's review rules, checked on every pull request – so reviewers keep up with AI-sized change.**

</div>

## Why

With AI coding assistants, the review load grows sharply: they write more code than ever, and every line of it ends up
in a pull request. The number and size of pull requests grows much faster than the number of people who can review
them – architects and senior developers become the bottleneck, and many pull requests get merged with a quick glance
or none at all.

YADE exists to mitigate this review overload. It takes the repeatable part of the load off the reviewers. Each of your team's review rules – "catch blocks do not
swallow exceptions", "disposable fields are disposed", "names follow the guideline" – becomes a short Markdown file,
and a language model checks every pull request against it, with file, line and a suggested fix. Before a rule checks
real code, it is measured in a **gym** on examples until it is reliable, with the cheapest model that is good enough.
You decide which finding becomes a comment. People review design; YADE checks the rules.

You use it from OpenCode or GitHub Copilot CLI by asking in plain words, or on the command line. For Windows, without
admin rights.

> **Status: preview.** The newest version is under
> [Releases](https://github.com/trosinde/yade/releases/latest) – a zip with `yade.exe`, the skills for your
> assistant, a demo rule repository and the manual as PDF.

## What you see

In OpenCode or Copilot CLI you ask in plain words; the assistant runs `yade` and shows its tables as they are. The
examples use the demo project that comes with the release.

### Your rules and where they stand

"show the rules of demo" – or on the command line:

```text
yade rules list --project demo
```

| # | Rule | Category | Title | Status | In review | Level | Severity | Cases bad / good | Measured | Next |
|---|---|---|---|---|---|---|---|---|---|---|
| 1 | DEMO-001 | code | No silent catch | draft | no | L2 | major | 1 / 2 | 2026-12-18 ✓ gpt-4.1-mini | measure |
| 2 | DEMO-003 | resources | Dispose disposable fields | observe | yes | L3 | critical | 0 / 0 | - | release when it held up |

**Status** is the rule's state (draft → observe → released), **In review** says whether it runs in a review,
**Level** how demanding the rule is (L1 mechanical to L4 systemic),
**Measured** shows the last measurement (`✓` and the model that passed, or `✗`), and **Next** is the next step for the
rule. `--active` shows only the rules in review.

### The gym: one rule, one model

"measure DEMO-001" – or `yade gym measure --project demo DEMO-001`. It prints one line per model call while it runs
(`[7/30] gpt-4.1-mini · bad: exception swallowed · run 3/5 · hit · 2.1 s · about 1 min left`). The cheapest model
runs first; a stronger one only when the cheaper one fails. Afterwards, and any time later at no cost, "show the gym
results of DEMO-001" – or `yade gym show DEMO-001 --project demo`:

DEMO-001 No silent catch · measured 2026-12-18 14:02 · 3 cases (dry run only) · 5 runs, gate 1 needs 4 of 5

| Model | bad: exception swallowed | good: exception logged | good: cancellation during shutdown | Total | Gate 1 | Cost USD | Ø time |
|---|---|---|---|---|---|---|---|
| gpt-4.1-mini | ■■■■■ | ■■■■■ | ■■■■■ | 100 % | passed | 0.004 | 3.1 s |
| gpt-4.1 | - | - | - | - | not measured | unknown | 0.0 s |

```text
Total cost: 0.004 USD for 15 calls
gpt-4.1: not measured: cheaper model gpt-4.1-mini passed
Proposal: gpt-4.1-mini
```

One box per run: ■ on a bad case means the rule found the problem, on a good case that it stayed quiet; □ is a miss.
**Gate 1** needs every problem found in at least 4 of 5 runs, **gate 2** (checked on release) no complaint about correct
code. Then the rule goes to `observe` with that model:

```text
yade gym release --project demo DEMO-001
Release DEMO-001 as observe with gpt-4.1-mini (gate 1 5/5, gate 2 0 false positives)
```

Wrong findings and missed problems from real pull requests become new test cases, so a rule gets better with use.

### Open pull requests

"which pull requests are open in demo" – or `yade review prs --project demo` (into the project's target branch):

```text
#42  Add order worker  Demo Author  feature -> main  2026-12-17
#43  Update logging  Demo Author  logging -> main  2026-12-18
```

### Review a pull request

"review pull request 42 in demo" – or `yade review run --project demo --pr 42`:

```text
PR 42 Add order worker (Demo Author) feature -> main
Rules: DEMO-003, DEMO-004
[1] [critical | L3] DEMO-003 src/Demo/OrderWorker.cs:14 Field _timer is IDisposable but never disposed.
    Fix: Dispose _timer in Dispose().
1 findings · 0.003 USD · saved %LOCALAPPDATA%\yade\reviews\…-pr42.json
```

Each rule looks only at the files it applies to; a rule with no such file in the pull request costs nothing. Then you go
through the findings one by one – the assistant shows the code around each line – and decide: **post** it as a comment
under your name (`yade review apply --project demo --pr 42 --finding 1`), **wrong** (it becomes a good test case for
the rule), or **skip**.

Without `--rule` all rules in review run (observe and released). Narrow them with `--category <name>` (folder below
`rules/`), `--status released` or `--status observe`, and `--set <name>`; they combine.

### Review all open pull requests

"run the open pull requests of demo against the resources rules" – the assistant asks for what you did not say: first
the **category** (or all), then the **status** (observe and released, or only one of them). It lists the open pull
requests, says how many model calls it can take at most and asks once. Then it reviews one pull request after the other,
one line each, and posts nothing. On the command line, per pull request and then the overview:

```text
yade review run --project demo --pr 42 --category resources --status observe
yade review run --project demo --pr 43 --category resources --status observe
yade review overview --project demo --pr 42,43
```

The overview reads the saved reviews (no model call) and shows only what needs attention, one table per rule category:
pull requests with findings as rows, rules with a hit as columns, the most severe finding in front.

Review overview · app · category resources · observe · 2 pull requests · 1 rule · 0.005 USD · 2026-12-18 15:10<br>
1 pull request with findings · 1 clean

**resources · 1 rule · 1 finding in 1 pull request**

|  | PR | Title | Author | DEMO-003 ᵒ | Findings | USD |
|---|---|---|---|---|---|---|
| 🔴 | #42 | Add order worker | Demo Author | 🔴 1 | 🔴 1 | 0.003 |
|  | Hits |  |  | 1 / 2 | 1 in 1 of 2 PRs | 0.005 |

```text
✓ Clean: #43 Update logging
```

With more than 8 rules in a category the table names the rules instead of giving each a column, so it still fits a chat.
A link below opens the same overview as a page in the browser, with every rule as a column and the findings on click
(or say "open the overview": `yade review overview --project demo --open`).

`✓` nothing found · `–` no file for the rule · `🔴` critical, `🟡` major, `⚪` minor with the number of findings · `×`
not run · `ᵒ` rule in observe · **Hits**: pull requests with a finding / pull requests checked. Clean pull requests,
errors and rules without a hit are one line each below the table; findings that are new since the last overview are
marked `new`. `--all` (or "full matrix") shows every pull request and every rule. Details only when you ask: "show
#42", or "go through #42" to post, reject or skip finding by finding as above.

## What YADE promises

- **Never more model than a rule needs.** Simple rules run on a cheap model, hard ones on a strong one.
- **Measured before it comments.** No rule reviews real code before it passed the gym.
- **Your models.** An API key endpoint in the OpenAI format, your own GitHub Copilot license, or both. The same model
  counts as the same rule model on both.
- **Nothing behind your back.** YADE never changes code, never pushes and never posts a comment you did not choose.
  Keys are stored encrypted for your Windows user; nothing of your project ends up in YADE's repository.

## Get started

1. **Install OpenCode Desktop** – from <https://opencode.ai/download>; YADE does not bring it along.
2. **Run the setup** – `Yade-win-Setup.exe` from the [newest release](https://github.com/trosinde/yade/releases/latest).
   It installs the YADE Manager, the command line `yade` and the skills, and updates itself.
3. **Follow the setup assistant** – model source, key, model check, first project.
4. **Restart OpenCode** and ask: "show the rules of demo" (with your project name).

For pipelines and without the manager there is still the zip `yade-<version>-win-x64.zip` with `yade setup`.
Step by step with every question explained: [Installation and setup](docs/manual/03-installation.md).

## Learn more

- **Manual** – as PDF `Yade-Manual-<version>.pdf` in the [newest release](https://github.com/trosinde/yade/releases/latest)
  and in the zip; source in [docs/manual](docs/manual/index.md)
- **Something does not work** – [Messages and troubleshooting](docs/manual/10-troubleshooting.md); the log of the day is in
  `%LOCALAPPDATA%\yade\logs`
- **Write rules** – [rule format](docs/rules.md) · **test cases and gates** – [gym](docs/gym.md)
- **All documents** – [docs/README.md](docs/README.md)
- **Development** – build, tests and release: [docs/development.md](docs/development.md)

## Roadmap

Done:

- **Rule format** – one Markdown file per rule with status, model, level and severity; `yade rules validate`
- **Model access** – one endpoint in the OpenAI format for models of all vendors, costs in USD
- **Repository cache** – one local copy per repository; only the changed files of a pull request are read
- **Gym** – test cases, 5 runs per model, gates 1 and 2, cheapest model first, early stop, results and costs
- **Release** – `observe` and `released` with a commit in the rule repository; back to `observe` at any time
- **Local review** – run the rules on a pull request, go through the findings, post the chosen ones
- **All open pull requests** – filter by category and status, one confirmation, overview of pull requests × rules
- **Rule improvement** – try a rule on a pull request, turn wrong and missed findings into test cases
- **Projects** – guided setup of code repository, rule repository, branches and models
- **GitHub Copilot** – your own Copilot license as a model source
- **Release package and manual** – zip with setup and skills for OpenCode and Copilot CLI, manual as PDF

Next: scheduled review of open pull requests with a quality report, new rules from review comments and architecture documents, a
pipeline step for released rules, the YADE Manager (window and tray). Details: [roadmap](docs/plan/roadmap.md).

Every change is first described in [`openspec/changes/`](openspec/changes) and then implemented – see
[Development](docs/development.md).

## Project

Privacy: YADE talks only to your Azure DevOps and to your model source; no telemetry.
· [Contributing](CONTRIBUTING.md) · [Report a vulnerability](SECURITY.md) · License: [MIT](LICENSE)
· Concept (German): [docs/konzept/yade-konzept.md](docs/konzept/yade-konzept.md)
