# YAAR – User Manual

**Every pull request checked against your team's rules – by a language model you chose per rule.**

Manual for developers, reviewers and rule owners. It shows how to install YAAR, connect your code and your rule
repository, measure a rule in the gym until it is reliable, release it, and review pull requests with it – all in the
**YAAR Manager**, the window on your computer. The command line and your AI assistant can do the same; chapter 13
shows how.

<!-- Title page: everything above "## Contents" becomes the title page of the PDF (build/ManualBuilder). The build script adds version and date. -->

## Contents

1. [Overview](01-overview.md) – what YAAR does, the life of a rule, the words used in this manual
2. [Requirements](02-requirements.md) – Windows, git, Azure DevOps access, a model source, OpenCode
3. [Installation and first start](03-installation.md) – the setup, the setup assistant, updates, uninstall
4. [The window](04-the-window.md) – areas, project, search, jobs, tray icon, settings
5. [Projects](05-projects.md) – connect a code repository and a rule repository
6. [Rules](06-rules.md) – the rules page, the rule detail, examples and wiki
7. [The gym: measure and release](07-gym.md) – test cases, measuring, reading the boxes, releasing, going back
8. [Review pull requests](08-review.md) – to do, open pull requests, run review, last run, going through findings
9. [Automation and posting](09-automation.md) – scheduled runs, budget, posting per author, notifications
10. [Reports](10-reports.md) – quality report, rule effectiveness, review coverage
11. [Models and costs](11-models.md) – API key or GitHub Copilot, model names, prices
12. [Updates, log and troubleshooting](12-troubleshooting.md) – updates, the diagnostic log, what a message means
13. [The command line and your AI assistant](13-command-line.md) – the zip, `yaar setup`, skills, commands for every page
14. [Pull request check in the pipeline](14-pipeline.md) – `yaar review pipeline`, step template, branch policy, permissions
15. [Reference](15-reference.md) – all commands, files, folders and environment variables
16. [The web client](16-web-client.md) – YAAR Web in a Docker container: running it, first start, roles, users, projects

Conventions: buttons and page names are in **bold** or in quotes, what you type or what YAAR prints is in `code`.
Values in angle brackets such as `<project>` are to be replaced. Examples use placeholders only: the server
`https://devops.example.local`, the project `demo`, the rules `DEMO-001` to `DEMO-005` and the pull requests `42` to
`45`.

Pictures: the pictures show the real manager with synthetic demo data. [images/README.md](images/README.md) lists
them and how they are made. How YAAR works inside is not part of this manual: see
[Architecture](../architecture.md).
