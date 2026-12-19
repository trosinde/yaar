# YADE – User Manual

**Every pull request checked against your team's rules – by a language model you chose per rule.**

Manual for developers, reviewers and rule owners. It explains how to install YADE, connect it to your code and your
rule repository, try a rule on a real pull request, measure it in the gym until it is reliable, release it, and use
it to review pull requests – from OpenCode or GitHub Copilot CLI, or on the command line.

<!-- Title page: everything above "## Contents" becomes the title page of the PDF (build/ManualBuilder). The build script adds version and date. -->

## Contents

1. [Overview](01-overview.md) – what YADE does, how it works, the words used in this manual
2. [Requirements](02-requirements.md) – Windows, git, Azure DevOps access, a model source, an AI assistant
3. [Installation and setup](03-installation.md) – the setup with the manager, or the zip; `yade setup` step by step
4. [Projects](04-projects.md) – connect a code repository and a rule repository
5. [Rules](05-rules.md) – see your rules, what status and "In review" mean
6. [Improve a rule on a pull request](06-improve.md) – try a rule, judge its findings, turn mistakes into test cases
7. [The gym: measure and release](07-gym.md) – test cases, measuring, results, releasing, going back, improving a rule that does not pass
8. [Review pull requests](08-review.md) – run the rules, go through the findings, post them
9. [Models and costs](09-models.md) – API key or GitHub Copilot, model names, prices
10. [Messages and troubleshooting](10-troubleshooting.md) – what a message means and what to do
11. [Reference](11-reference.md) – all commands, files, folders and environment variables
12. [The YADE Manager](12-manager.md) – first start, the window, training, review, settings, updates, diagnostic log
13. [Pull request check in the pipeline](13-pipeline.md) – `yade review pipeline`, step template, branch policy, permissions

Conventions: what you type or what YADE prints is in `code`. Values in angle brackets such as `<project>` are to be
replaced. Examples use placeholders only: the server `https://devops.example.local`, the project `demo`, the rules
`DEMO-001` to `DEMO-004` and the pull request `42`.
