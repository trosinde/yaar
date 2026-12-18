# YADE – Yet Another Digital Expert

Rule-based review of pull requests with large language models: each rule has its own model, rules are
measured in a gym before they review real pull requests.

Status: preview. Concept (German): [docs/konzept/yade-konzept.md](docs/konzept/yade-konzept.md).

## Install (Windows)

1. Download `yade-<version>-win-x64.zip` from the GitHub releases and unpack it, e.g. to `%LOCALAPPDATA%\Programs\yade`.
2. Run `yade setup` there: it installs the skills for OpenCode and Copilot CLI (`~/.agents/skills`), asks for the model
   endpoint and your first project, and offers to add the folder to your PATH.
3. Store the API key: `yade models key set` (paste the key; stored encrypted).
4. Follow [docs/try-it.md](docs/try-it.md) once, or ask OpenCode: "show my YADE projects".

## Use

The common path – see rules, improve one on a pull request, measure, release, review – with the commands for each
step: **[docs/guide.md](docs/guide.md)**.

```text
yade rules list --project <project>
yade gym measure <rule-id> --project <project>
yade gym release <rule-id> --project <project> --status observe
yade review run --project <project> --pr <id>
```

All commands: `yade` without arguments. Docs: [guide](docs/guide.md), [rules](docs/rules.md), [gym](docs/gym.md), [review](docs/review.md),
[model access](docs/model-access.md), [repository cache](docs/repo-cache.md).
