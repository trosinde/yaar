# Overview

## What YADE does

A team agrees on rules for its code: "catch blocks do not swallow exceptions", "every public API call checks its
preconditions". Reviewers check them by hand, again and again, and miss some when they are short of time.

YADE checks every pull request against these rules for you. Each rule is a short Markdown file in a rule repository
of your team. For each rule a language model reads the change of the pull request and reports where the rule is
broken – with file, line and a suggested fix. You decide which finding is posted as a comment.

Before a rule checks real pull requests, it goes to the **gym**: YADE runs it several times against examples where it
must find something and examples where it must stay quiet, with several models, and proposes the cheapest model that
is reliable. Only then do you release the rule.

You use YADE from your AI assistant – OpenCode or GitHub Copilot CLI – by asking in plain words, for example
"show the rules of demo" or "review pull request 42". The assistant runs the `yade` command line for you. Everything
also works on the command line directly.

What YADE does not do:

- It never changes your code and never pushes to any repository. Releasing a rule makes a local commit in the rule
  repository; you push it.
- It never posts a comment without you: you choose each finding. (A pipeline step for released rules is planned,
  see the [roadmap](../plan/roadmap.md).)
- It does not decide for you whether a rule is good. It measures and shows the result; you release.

## How it works

```text
 You, in OpenCode or        yade (command line)                 Azure DevOps
 Copilot CLI           ->   reads the rules, gets the change   ->  pull requests, comments
 "review pull request 42"   of the pull request, asks a model
                            per rule, shows the findings        ->  model source: API key endpoint
                                                                    or your GitHub Copilot license
```

1. You ask your assistant. A YADE skill tells it which `yade` command to run.
2. YADE reads the rules of the project from your rule repository and fetches only the changed files of the pull
   request into a local cache.
3. For each rule whose files are affected, one model call: the rule, the change, and a tool to read more of a file.
4. The findings come back to you, one by one. You confirm or reject them; confirmed ones become comments.

## The life of a rule

```text
 draft ──improve on PRs──► measure in the gym ──► observe ──trial on real PRs──► released
   ▲                                                  │                              │
   └──────────── wrong findings and missed problems become test cases ◄───────────────┘
```

| Status | Meaning | Runs in a review | Comments |
|---|---|---|---|
| `draft` | being written or improved | only when you name it | never |
| `observe` | released for a trial | yes | only when you post them |
| `released` | trusted | yes | yes; also in the pipeline (planned) |
| `deprecated` | retired | no | no |

## Words used in this manual

| Word | Meaning |
|---|---|
| Rule | One Markdown file `rules/<category>/<name>.md` with an id such as `DEMO-001`, a status, a model, a level and a severity |
| Rule repository | The git repository of your team that holds the rules, the test cases and the gym results |
| Project | Your link between one code repository (with its target branch) and one rule repository (with its branch) |
| Finding | One place where a rule is broken: file, line, message, fix |
| Test case | An example for the gym: **bad** (the rule must find something) or **good** (the rule must stay quiet) |
| Gate 1 | Every bad case found in at least 4 of 5 runs |
| Gate 2 | No finding on any good case |
| False positive | A finding that is wrong; it becomes a good test case |
| Skill | Instructions for your AI assistant; `yade setup` installs them |
