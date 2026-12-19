# Overview

## What YADE does

A team agrees on rules for its code: "catch blocks do not swallow exceptions", "disposable fields are disposed",
"names follow the guideline". Reviewers check them by hand, again and again, and miss some when they are short of time.

YADE checks every pull request against these rules for you. Each rule is a short Markdown file in a rule repository
of your team. For each rule a language model reads the change of the pull request and reports where the rule is
broken – with file, line and a suggested fix. You decide which finding is posted as a comment.

Before a rule checks real pull requests, it goes to the **gym**: YADE runs it several times against examples where it
must find something and examples where it must stay quiet, with several models, and proposes the cheapest model that
is reliable. Only then do you release the rule.

You work with YADE in the **YADE Manager**, a window and a tray icon on your Windows computer. The start page "To do"
shows what waits for you: findings to decide, a review to start, rules waiting in training.

![The page "To do" of the YADE Manager: findings in two pull requests waiting for a decision, "Run review now", a rule waiting for its release](images/todo.png)

What YADE does not do:

- It never changes your code and never pushes code. Releasing a rule makes a commit in the rule repository; pushing
  it is your choice ("Publish to the rule branch through a pull request").
- It never posts a comment without your decision – or, if you want that, only the findings of released rules for the
  authors you allow ([chapter 9](09-automation.md)).
- It does not decide for you whether a rule is good. It measures and shows the result; you release.

## The way through YADE

1. **Install** the setup and go through the five steps of the setup assistant: where the models come from, a
   model check, your first project, the gym models, OpenCode ([chapter 3](03-installation.md)).
2. **Train** your rules: the page **Rules** shows each rule with its next step – add test cases, measure, release
   ([chapters 6](06-rules.md) and [7](07-gym.md)).
3. **Review**: **Run review now** checks the open pull requests with the rules in review; **Go through findings**
   lists the findings and shows the chosen one; you post it, mark it wrong or skip it ([chapter 8](08-review.md)).
4. **Automate** when you trust it: scheduled runs on weekdays, a budget per run, posting per author
   ([chapter 9](09-automation.md)).
5. **Report**: quality of the pull requests, which rules earn their tokens, where nobody reviewed
   ([chapter 10](10-reports.md)).

## The life of a rule

```text
 draft ──measure in the gym──► observe ──trial on real pull requests──► released
   ▲                               │                                       │
   └──── wrong findings and missed problems become test cases ◄────────────┘
```

| Status | Meaning | Runs in a review | Comments |
|---|---|---|---|
| draft | being written or improved | no (only when you try it on one pull request) | never |
| observe | released for a trial | yes | only when you post them |
| released | trusted | yes | yes; also in the pipeline and, if you allow it, automatically |
| deprecated | retired | no | no |

## Words used in this manual

| Word | Meaning |
|---|---|
| Rule | One Markdown file in the rule repository with an id such as `DEMO-001`, a status, a model, a level and a severity |
| Rule repository | The git repository of your team that holds the rules, the test cases and the gym results |
| Project | Your link between one code repository (with its target branch) and one rule repository (with its branch) |
| Finding | One place where a rule is broken: file and line with the quoted code, why it breaks the rule there, the concrete change |
| Test case | An example for the gym: **bad** (the rule must find something) or **good** (the rule must stay quiet) |
| Gate 1 | Every bad case found in at least 4 of 5 runs |
| Gate 2 | No finding on any good case |
| False positive | A wrong finding; it becomes a good test case |
| Level | How demanding a rule is: L1 mechanical, L2 convention, L3 design, L4 systemic |
| Severity | critical, major or minor |
| Job | Work that runs in the background of the manager: a measurement, a review run, a release |
| Skill | Instructions for your AI assistant (OpenCode, GitHub Copilot CLI); the setup installs them |
