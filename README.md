<div align="center">

# YADE – Yet Another Digital Expert

**Every pull request checked against your team's rules – by a language model you chose per rule.**

</div>

Your team has rules for its code, and reviewers check them by hand – again and again, and not always. YADE does that
part for you: each rule is a short Markdown file, a language model checks every pull request against it and reports
file, line and a suggested fix. Before a rule checks real code it goes through a **gym**, where it is measured on
examples until it is reliable – with the cheapest model that is good enough. You decide which finding becomes a
comment. You use it from OpenCode or GitHub Copilot CLI by asking in plain words, or on the command line. For
Windows, without admin rights.

> **Status: preview.** The newest version is under
> [Releases](https://github.com/trosinde/yade/releases/latest) – a zip with `yade.exe`, the skills for your
> assistant, a demo rule repository and the manual as PDF.

## Why YADE

### One rule, one model

Simple rules run on a cheap model, hard ones on a strong one. The gym tries the cheapest model first and only moves
up when it fails – so you never pay for more model than a rule needs.

```text
model-b   bad: exception swallowed ■■■■■  good: exception logged ■■■■■  100 %  gate 1 passed  0.004 USD
model-a   not measured: cheaper model model-b passed
Proposal: model-b
```

### Measured before it comments

A rule is released only when it found every problem in at least 4 of 5 runs and never complained about correct code.
Wrong findings and missed problems from real pull requests become new test cases, so a rule gets better with use.

### Your rules at a glance

```text
| # | Rule     | Title                                  | Status  | In review | Cases bad / good | Next                    |
| 1 | DEMO-001 | Catch blocks do not swallow exceptions | draft   | no        | 1 / 2            | measure                 |
| 2 | DEMO-003 | Disposable fields are disposed         | observe | yes       | 2 / 1            | release when it held up |
```

### Use your own Copilot license

Models come from an API key endpoint in the OpenAI format, from your own GitHub Copilot license, or both. The same
model counts as the same rule model on both, so you can measure on your computer with Copilot and run the rule
anywhere else through the endpoint.

### Nothing happens behind your back

YADE never changes code, never pushes and never posts a comment you did not choose. Keys are stored encrypted for
your Windows user; nothing of your project ends up in YADE's repository.

## Before and after

**Before:** open the pull request, go through the files, remember the twenty rules of the team, write the same
comment for the fifth time.

**After:** one sentence to your assistant:

```text
review pull request 42 in demo
```

and you go through the findings one by one: post, wrong, or skip.

## Get started

1. **Download and unpack** – `yade-<version>-win-x64.zip` from the
   [newest release](https://github.com/trosinde/yade/releases/latest) into a folder of its own, for example
   `%LOCALAPPDATA%\Programs\yade`.
2. **Run the setup** – open a terminal in that folder and run `.\yade setup`. It asks five questions: where the models
   come from (API key or GitHub Copilot), your first project, and whether to add YADE to your PATH. Enter keeps what is
   already set.
3. **Restart your assistant** – close OpenCode or Copilot CLI completely and start it again.
4. **Test** – ask your assistant: "show the rules of demo" (with your project name).

Step by step with every question explained: [Installation and setup](docs/manual/03-installation.md).

## Learn more

- **Manual** – as PDF `Yade-Manual-<version>.pdf` in the [newest release](https://github.com/trosinde/yade/releases/latest)
  and in the zip; source in [docs/manual](docs/manual/index.md)
- **Something does not work** – [Messages and troubleshooting](docs/manual/10-troubleshooting.md)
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
- **Rule improvement** – try a rule on a pull request, turn wrong and missed findings into test cases
- **Projects** – guided setup of code repository, rule repository, branches and models
- **GitHub Copilot** – your own Copilot license as a model source
- **Release package and manual** – zip with setup and skills for OpenCode and Copilot CLI, manual as PDF

Next: review of all open pull requests at once, new rules from review comments and architecture documents, a
pipeline step for released rules, a tray app. Details: [roadmap](docs/plan/roadmap.md).

Every change is first described in [`openspec/changes/`](openspec/changes) and then implemented – see
[Development](docs/development.md).

## Project

Privacy: YADE talks only to your Azure DevOps and to your model source; no telemetry.
· [Contributing](CONTRIBUTING.md) · [Report a vulnerability](SECURITY.md) · License: [MIT](LICENSE)
· Concept (German): [docs/konzept/yade-konzept.md](docs/konzept/yade-konzept.md)
