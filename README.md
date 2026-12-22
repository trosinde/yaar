<div align="center">

# YAAR – Yet Another AI Reviewer

**Your team's review rules, checked on every pull request – so reviewers keep up with AI-sized change.**

[Get started](#get-started) · **[Rules: do's and don'ts](#rules-dos-and-donts)** · [Manual](docs/manual/index.md) ·
[Releases](https://github.com/trosinde/yaar/releases/latest)

<img src="docs/assets/hero.png" width="860" alt="The YAAR Manager, page To do: three findings in two pull requests waiting for a decision, Run review now, and a rule waiting in training">

</div>

With AI coding assistants, the review load grows sharply: they write more code than ever, and every line of it ends up
in a pull request. Architects and senior developers become the bottleneck, and many pull requests get merged with a
quick glance or none at all.

YAAR takes the repeatable part of that load off the reviewers. Each of your team's review rules – "catch blocks do not
swallow exceptions", "disposable fields are disposed", "names follow the guideline" – is a short Markdown file, and a
language model checks every pull request against it, with file, line and a suggested fix. Before a rule checks real
code, it is measured in a **gym** until it is reliable, with the cheapest model that is good enough. You decide which
finding becomes a comment. People review design; YAAR checks the rules.

All of it in the **YAAR Manager**, a window and a tray icon on your Windows computer, without admin rights. The command
line `yaar` and the skills for OpenCode and GitHub Copilot CLI do the same, for those who prefer a terminal or a
chat, and for the build pipeline.

> **Status: preview.** The newest version is under
> [Releases](https://github.com/trosinde/yaar/releases/latest) – with the setup, the zip for pipelines and the manual
> as PDF.

## Why YAAR

### Measured before it comments

A rule goes to the gym first: several runs per example and model, the cheapest model first. ■ means the run did what
it should. Only a model that finds every problem in at least 4 of 5 runs – and never complains about correct code – can
be released.

<img src="docs/assets/feature-gym.png" width="720" alt="The gym: model-a failed gate 1 with 3 of 5 runs, model-b passed every run, the stronger model was not needed">

### You decide what is posted

Findings come one at a time, most severe first: the rule, the code around the line and the comment exactly as it will
appear in the pull request. Post it, mark it wrong – it becomes a test case, so the rule gets better – or skip it.
Reviews made on one computer travel to a colleague's manager or to YAAR Web – in a team automatically through YAAR Web
(Settings › Shared results, "Sync" on Open pull requests), otherwise as a file (Settings › Export and import › Review
results) – so nobody pays for the same review twice. Everyone still posts under the own name.

<img src="docs/assets/feature-review.png" width="720" alt="Going through findings: a critical finding of the rule Dispose disposable fields with the code and the comment as it will appear in the pull request">

### Runs by itself when you trust it

Scheduled runs on weekdays, a budget per run, only new and changed pull requests. Findings of released rules can be
posted automatically for the authors you allow; everything else waits for you.

### See where quality stands

The quality report shows how many pull requests have critical or major findings, per month, level and folder. Rule
effectiveness shows which rules earn their tokens, review coverage what YAAR found where nobody looked.

<img src="docs/assets/feature-report.png" width="720" alt="The quality report: share of pull requests with critical or major findings, findings per pull request, cost, pull requests per month by worst finding, findings by level, hotspots">

## Before and after

**Before:** a senior developer opens every pull request, looks for swallowed exceptions, undisposed streams and wrong
names – again and again – and has no time left for the design.

**After:** YAAR has checked the open pull requests at 07:10. "To do" says "Go through 3 findings"; three clicks later
the comments are in the pull requests, and the reviewer looks at the design.

## Get started

1. **Download and install** – `YaarManager-win-Setup.exe` from the
   [newest release](https://github.com/trosinde/yaar/releases/latest), start it with a double-click. No admin prompt
   appears; the YAAR Manager starts and adds itself to "Start with Windows".
2. **Follow the setup assistant** – where the models come from (GitHub Copilot or an API key), the model check, and
   your first project: the code repository in Azure DevOps and your rule repository.
3. **Train a rule** – on the page **Rules**, press the next step of a rule: **Measure**, then **Release as observe**.
4. **Review** – **To do** › **Run review now** › **Start**, then **Go through findings**.

**Writing your own rules?** Read [Rules: do's and don'ts](#rules-dos-and-donts) first: what a rule can judge, what belongs to
another tool, and a checklist before the gym.

To write and improve rules with an AI assistant, install [OpenCode Desktop](https://opencode.ai/download) too; the
manager finds it. Step by step: [Installation and first start](docs/manual/03-installation.md).

## Rules: do's and don'ts

A rule can only judge what the model has in front of it. That is the changed files that match `applies_to`, as a diff with
three lines around each change. It can read a file when it knows the exact path, and see the names in a folder
when the rule asks for it with `list_folder`; it cannot search or find callers.

### First: is it a rule at all?

| What decides it | Then | Example |
|---|---|---|
| Counting or looking up, always with one right answer | **No rule** – analyzer, architecture test or scanner | "A class implements more than five interfaces" |
| Judgement, and the change shows enough | **Rule** | "The new method does not fit the purpose of this interface" |
| Judgement, and one more known file is needed | **Rule that names the file** | "This is a second implementation of a workflow that exists" |
| A search through the whole code | **No rule** – code analysis, or keep an overview file and let the rule read it | "Nobody calls this method any more" |

### Do and don't

| Do | Don't |
|---|---|
| One problem per rule | Several topics joined by "and" – nobody knows what the gym measured |
| `applies_to` as narrow as possible; both sides when two files must fit together | Leave it empty – the rule then runs, and costs, on every pull request |
| Say what to look for, what to read and what to compare: "compare steps, checks and order" | "Check the architecture", "is it similar?" |
| `Fail when` that points to one line | "Code is messy" |
| List the look-alikes that are fine under `Do not flag` | Trust the model to know your exceptions |
| Put paths, a short table or terms the change does not show into `Context` | Links, wiki pages or half the architecture handbook – links are not opened, and too much context distracts |
| Ask for the reading: "Read the whole file with read_file" | Expect the model to look around by itself |
| File names that differ per folder: "Call list_folder on `docs` and read the files that start with `design`" | A list of file names in `Context` – it goes out of date |
| Report a missing piece on the line that causes it, for example the new property without a migration | Report something that has no line |
| Test rules that read files with a real pull request | Rely on synthetic cases only – there the file is missing or already in the diff |
| Keep a new rule on observe until the team agrees with its findings | Enforce a personal preference |

### The same idea, wrong and right

```markdown
<!-- Don't: a tool answers these exactly, every time, for free -->
## Fail when
- Domain references Infrastructure.
- A class has more than 3 interfaces.

<!-- Do: this needs judgement -->
## Fail when
- The added member does not fit the purpose of the interface.
```

### When the change does not show enough

Take the first way that works:

1. **Widen `applies_to`** – shows more files, but only those the pull request changes.
2. **Put the fact into `Context`** – good for a few stable sentences; it goes into every call.
3. **Name the file to read** – needs the exact path from the root of the repository.
4. **Keep an overview file** in the code repository, for example `docs/building-blocks.md` – one short read instead of many. It
   has to stay up to date: an outdated one makes the rule judge wrongly.

Every read sends everything so far again, so it costs tokens and time. The limits: 400 lines per read, 8 rounds with an API key – after that
the rule ends with an error – and 5 minutes per call with GitHub Copilot.

### Before a rule goes to the gym

- [ ] No test, analyzer or scanner can decide it.
- [ ] The diff is enough, or the path to the rest is named.
- [ ] The rule asks for the reading and names what to compare.
- [ ] `applies_to` covers both sides when two places have to fit together.
- [ ] `Fail when` points to a line.
- [ ] `Do not flag` lists what looks similar and is allowed.
- [ ] A real pull request is among the test cases if the rule reads files.

Your AI assistant checks this for you: ask "is DEMO-001 a good rule?" and the skill `yaar-rule-check` answers with 🟢, 🟡 or 🔴 and the next
step. A 🔴 rule goes back to draft, locally until you push. Whether a well-built rule also hits shows only the gym. More:
[what makes a good rule](docs/manual/06-rules.md#what-makes-a-good-rule).

## Learn more

- **Manual** – as PDF `Yaar-Manual-<version>.pdf` in the [newest release](https://github.com/trosinde/yaar/releases/latest);
  source in [docs/manual](docs/manual/index.md)
- **Command line and AI assistant** – the zip, `yaar setup`, the skills and a command for every page:
  [chapter 13](docs/manual/13-command-line.md)
- **In the build pipeline** – released rules on every pull request: [chapter 14](docs/manual/14-pipeline.md)
- **In the browser** – YAAR Web for several projects in one Docker container, with roles for server admins, project
  admins and reviewers, and the reports of the manager. Every release brings it: the image `ghcr.io/trosinde/yaar-web:<version>`, a Compose file that
  names exactly this image, and the image as a file for servers without access to `ghcr.io`. Server admins see when a
  newer release exists, with the backup and update commands to copy: [chapter 16](docs/manual/16-web-client.md)
- **Something does not work** – [Updates, log and troubleshooting](docs/manual/12-troubleshooting.md)
- **Write rules** – [do's and don'ts](#rules-dos-and-donts) · [rule format](docs/rules.md) · **test cases and gates** – [gym](docs/gym.md)
- **How it works inside** – [Architecture](docs/architecture.md) · all documents: [docs/README.md](docs/README.md)
- **Development** – build, tests, screenshots and release: [docs/development.md](docs/development.md)

## What YAAR promises

- **Never more model than a rule needs.** Simple rules run on a cheap model, hard ones on a strong one.
- **Measured before it comments.** No rule reviews real code before it passed the gym.
- **Your models.** An API key endpoint in the OpenAI format, your own GitHub Copilot license, or both – or
  none for now: rules, results and reports can be read without one.
- **Nothing behind your back.** YAAR never changes code and never posts a comment you did not choose or allow. Keys are
  stored encrypted for your Windows user; nothing of your project ends up in YAAR's repository.

## Roadmap

Done:

- **Rule format and gym** – one Markdown file per rule; test cases, 5 runs per model, gates 1 and 2, cheapest model
  first, results and costs
- **Release** – observe and released with a commit in the rule repository; back to observe at any time
- **Review** – run the rules on pull requests, go through the findings, post the chosen ones; overview of pull
  requests × rules
- **Model access** – one endpoint in the OpenAI format for models of all vendors, or your GitHub Copilot license
- **YAAR Manager** – window and tray: setup assistant, training, review, jobs, settings, updates
- **Automation** – scheduled runs, budget, posting per author, notifications
- **Reports** – quality report, rule effectiveness, review coverage, costs per month with execution and training
  (every model call counted, calls without price named instead of added as 0), performance with reviews per period and
  time and cost per rule, rules without findings marked as removal candidates
- **Pipeline** – pull request check with the released rules in Azure Pipelines
- **Examples and wiki** – examples in every released rule, a wiki page per rule linked from every comment
- **One cause, one comment** – findings that one correction removes are one entry, one decision and one comment, also between
  rules; every single finding stays stored for the statistics
- **New rules from review comments** – Train › New rules in the manager and in YAAR Web: choose reviewers, collect their
  comments of a period, let YAAR group them into candidates with its own model access (no OpenCode needed), write the
  chosen ones as draft rules with synthetic test cases and measure them in the gym
- **Improve without OpenCode** – a rule that fails the gym gets a proposal from YAAR: the cause, the change as a diff and a
  synthetic case; accept it and measure again, at most three rounds
- **Review results between computers** – export the saved reviews of a project and import them in another manager or in
  YAAR Web, with a preview; imported reviews count like own ones and cost nothing there
- **Shared results in a team** – managers share their reviews through YAAR Web with a results key per project: "Sync",
  "Share now" and a column "Shared"; posting stays under the own name, a self-signed certificate is trusted only after its
  fingerprint was confirmed

In progress: **YAAR Web** – the web client in a Docker container: sign-in, roles, users, projects, reviews, gym,
reporting, webhooks and a certificate signed by IT.

Next: new rules from free text and architecture documents. Details: [roadmap](docs/plan/roadmap.md).

Every change is first described in [`openspec/changes/`](openspec/changes) and then implemented – see
[Development](docs/development.md).

## Sister project: PR-Agent

[PR-Agent](https://github.com/The-PR-Agent/pr-agent) is the open-source AI pull request reviewer, originally from
Qodo and now maintained by the community. YAAR reads the rule files of an existing PR-Agent setup unchanged and only
adds optional fields (`model`, `status`, `sets`), so one rule repository serves both: PR-Agent keeps reviewing as
before, and YAAR measures the same rules in the gym and runs them with the cheapest model that is good enough.
Details: [rule format](docs/rules.md).

## Project

Privacy: YAAR talks only to your Azure DevOps and to your model source; no telemetry.
· [Contributing](CONTRIBUTING.md) · [Report a vulnerability](SECURITY.md) · License: [MIT](LICENSE)
· Concept (German): [docs/konzept/yaar-konzept.md](docs/konzept/yaar-konzept.md)
