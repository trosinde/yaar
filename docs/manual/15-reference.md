# Reference

## Commands

`--project <name>` can replace `<root>` (the rule folder) and `--repo <url>` in every command.

| Command | What it does |
|---|---|
| `yade setup [--skills-dir <dir>] [--no-path]` | skills, model source, key, model check, first project, PATH |
| `yade --version` | version, commit, build time, path of the exe |
| `yade projects` | list projects |
| `yade projects add` / `edit <name>` | guided dialogue (chapter 13) |
| `yade projects add <name> --repo <url> [--branch <b>] (--rules <folder> \| --rules-repo <url> [--rules <folder>]) [--rules-branch <b>]` | add without questions |
| `yade projects show\|sync\|remove <name>` | show, fetch newest rules, forget |
| `yade rules list <root> [--active] [--plain]` | table of rules (chapter 6) |
| `yade rules validate <root>` | check all rule files |
| `yade rules examples <root> [<rule>]` | write `## Examples` from the synthetic cases (chapter 6) |
| `yade rules wiki <root> [--publish [--page-url <url>]]` | one wiki page per rule into the wiki folder; `--publish` also sets the link template, commits and pushes (chapter 6) |
| `yade models list` | models you can use |
| `yade models select --project <name>` | choose the gym models |
| `yade models key set\|clear` | store or remove the API key |
| `yade models copilot on\|off` | GitHub Copilot as model source |
| `yade models copilot login` | sign in to GitHub Copilot with a code in the browser |
| `yade settings export <file> [--include-api-key \| --no-expiry]` | settings as an encrypted file; asks for the password hidden, or reads one line from standard input; valid for 24 hours |
| `yade settings import <file> [--dry-run] [--overwrite] [--delete-after]` | imports new entries, with `--overwrite` also changed ones; `--dry-run` only shows the list; an expired file is deleted |
| `yade gym measure <root> <rule> [--models <id,id>] [--runs <n>] [--parallel <n>] [--max-measurements <n>] [--all] [--no-push]` | measure a rule; the result goes to the rule branch through a pull request (chapter 7) |
| `yade gym status [<root>]` | running and recent measurements |
| `yade gym show <root> <rule> [--list]` | last or all results |
| `yade gym classify <root> <rule> [--model <id>]` | propose level and severity |
| `yade gym release <root> <rule> [--status observe\|released] [--model <id>] [--level <id>] [--severity critical\|major\|minor] [--no-commit] [--no-push]` | release or demote; through a pull request into the rule branch unless `--no-push` (then a local commit) |
| `yade gym add-case <root> <rule> --name <n> --expect finding\|clean --file <path> --from <file> [--line <n>]` | add a test case from a local file |
| `yade review prs --repo <url>` | open pull requests into the target branch |
| `yade review run <root> --repo <url> --pr <id> [--rule <id> \| [--category <name>] [--status observe\|released] [--set <name>]]` | run the rules (chapter 8) |
| `yade review overview <root> --repo <url> --pr <id>[,<id>…] [--all] [--open]` | matrix of the saved reviews: pull requests × rules, one table per category, and the same as an HTML page; no model call (chapter 8) |
| `yade review overview <root> --repo <url> --open` | open the page of the last overview in the browser |
| `yade review show --repo <url> --pr <id> [--finding <n>] [--context <lines>]` | findings with code |
| `yade review apply --repo <url> --pr <id> --finding <n>[,<n>]` | post findings as comments |
| `yade review false-positive <root> --repo <url> --pr <id> --finding <n> [--reason "<why it is wrong>"]` | wrong finding → good case with the reason |
| `yade review missed <root> --repo <url> --pr <id> --rule <id> --file <path> [--line <n>]` | missed problem → bad case |
| `yade review pipeline <root> [--repo <url>] [--pr <id>] [--category <name>] [--fail-on major\|critical\|minor\|none] [--no-comments]` | pull request check in the build pipeline: released rules, posts their findings, fails the build (chapter 14) |
| `yade stats collect [--project <name>]` | move the usage notes of reviews into branch `yade-stats` of the rule repository |
| `yade stats show <root> [--since <yyyy-MM-dd>] [--json]` | per rule: reviews, applicable, findings, tokens, cost, marks (chapter 13) |
| `yade report quality <root> [--from <date>] [--to <date>] [--open-prs] [--mine] [--review-new [--yes]]` | quality report over the saved reviews; `--review-new` reviews pull requests without a review first (chapter 13) |
| `yade report effectiveness <root> [--from <date>] [--threads]` | rule effectiveness with decisions, precision, marks and readiness |
| `yade report coverage <root> [--from <date>] [--to <date>] [--group <reviewer group>] [--mine]` | review coverage of the completed pull requests |
| `yade report costs <root> [--planned-rules <n>] [--refresh]` | costs of execution and training of the whole team |
| `yade report … [--format md\|json] [--out <file>]` | every report as Markdown (default) or JSON (costs: `csv`), on the screen or into a file |
| `yade cache list` / `prune [--older-than <days>] [--max-size <GB>]` | local repository cache |

Exit codes: `0` success, `1` error or gate failed, `2` wrong usage (the usage is printed).

## Skills for your assistant

The skills and what to say to your assistant: [chapter 13](13-command-line.md#skills).

## Files and folders

All under `%LOCALAPPDATA%\yade` unless set otherwise; nothing of it belongs into a repository.

| Path | Content | Other place |
|---|---|---|
| `projects.json` | your projects | `YADE_PROJECTS` |
| `models.json` | endpoint, Copilot on/off, prices | `--models`, `YADE_MODELS` |
| `keys\` | API key, encrypted for your Windows user | – |
| `rules\<project>` | working folders of cloned rule repositories | chosen per project |
| `cache\` | bare clones of code repositories (only changed files are read) | `--cache`, `YADE_CACHE` |
| `reviews\` | saved review results (the latest per pull request, and in `history\` one per commit, at most 20), last overview per selection, overview page | `YADE_REVIEWS` |
| `gym-runs\` | status of running measurements | `--runs-dir`, `YADE_GYM_RUNS` |
| `stats\outbox\` | usage notes of reviews, until `yade stats collect` | `--stats`, `YADE_STATS` |
| `stats\repos\` | small clones of the rule repositories' branch `yade-stats` | `--stats`, `YADE_STATS` |
| `stats\triage\repos\` | clones of the branch `yade-stats` for the shared decisions on findings | `--stats`, `YADE_STATS` |
| `logs\yade-<yyyy-MM-dd>.log` | diagnostic log of manager, installer and command line, kept 30 days | `YADE_LOGS` |
| `manager.json` | settings of the manager: last project and page, automation, reviewer groups | – |
| `posting.json` | posting per author (Allow, Ask, Block) | – |
| `reports\` | reports exported from the manager as Markdown | – |

In the **rule repository**:

| Path | Content |
|---|---|
| `rules/<category>/<name>.md` | the rules ([rules.md](../rules.md)) |
| `evaluation/expected-findings.md` | test cases ([gym.md](../gym.md)) |
| `evaluation/feedback/<rule>/` | test cases from reviews with the reason why a finding was wrong |
| `evaluation/results/<rule>/<time>.json` | gym results, committed with the release |
| `yade.json` | gym models, default model, levels, severities, `stats`, `triage` (`shared`, `lineTolerance`) |
| branch `yade-stats`: `records/<yyyy>/<MM>/<time>-<id>.json` | usage notes of reviews, one file per review |
| branch `yade-stats`: `triage/<repository>/pr<N>/<time>-<id>.json` | decisions on findings, one file per decision, with who decided |

## Environment variables

| Variable | Purpose |
|---|---|
| `YADE_API_KEY` | API key (name changeable in `models.json`, `apiKeyEnv`) |
| `YADE_COPILOT_TOKEN` | GitHub token for Copilot instead of the stored sign-in |
| `YADE_AZDO_TOKEN` | personal access token for Azure DevOps instead of the Windows sign-in |
| `YADE_PROJECTS`, `YADE_MODELS`, `YADE_CACHE`, `YADE_REVIEWS`, `YADE_GYM_RUNS`, `YADE_STATS`, `YADE_LOGS` | other places for the files above |

## Further technical documents

[rules.md](../rules.md) (rule format) · [gym.md](../gym.md) (test case format, gates) ·
[review.md](../review.md) · [model-access.md](../model-access.md) · [repo-cache.md](../repo-cache.md) ·
[decisions.md](../decisions.md)
