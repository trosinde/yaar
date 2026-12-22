# Reference

## Commands

`--project <name>` can replace `<root>` (the rule folder) and `--repo <url>` in every command.

| Command | What it does |
|---|---|
| `yaar setup [--skills-dir <dir>] [--no-path]` | skills, model source, key, model check, first project, PATH |
| `yaar --version` | version, commit, build time, path of the exe |
| `yaar projects` | list projects |
| `yaar projects add` / `edit <name>` | guided dialogue (chapter 13) |
| `yaar projects add <name> --repo <url> [--branch <b>] (--rules <folder> \| --rules-repo <url> [--rules <folder>]) [--rules-branch <b>]` | add without questions |
| `yaar projects show\|sync\|remove <name>` | show, fetch newest rules, forget |
| `yaar rules list <root> [--active] [--plain]` | table of rules (chapter 6) |
| `yaar rules validate <root>` | check all rule files |
| `yaar rules examples <root> [<rule>]` | write `## Examples` from the synthetic cases (chapter 6) |
| `yaar rules wiki <root> [--publish [--page-url <url>]]` | one wiki page per rule into the wiki folder; `--publish` also sets the link template, commits and pushes (chapter 6) |
| `yaar models list` | models you can use |
| `yaar models select --project <name>` | choose the gym models |
| `yaar models key set\|clear` | store or remove the API key |
| `yaar models copilot on\|off` | GitHub Copilot as model source |
| `yaar models copilot login` | sign in to GitHub Copilot with a code in the browser |
| `yaar settings export <file> [--include-keys]` | settings as one file; with `--include-keys` the API key and the results keys travel too, then it asks for a password (hidden, or one line from standard input) and is valid for 24 hours, without them neither; `--include-api-key` still works |
| `yaar settings import <file> [--dry-run] [--overwrite] [--delete-after]` | imports new entries, with `--overwrite` also changed ones; `--dry-run` only shows the list; asks for a password only when the file has one; an expired file is deleted |
| `yaar review export <file> --project <name> [--since <yyyy-MM-dd>]` | the saved reviews of the project with their history and code quotes, for another computer or YAAR Web; never for the rule repository |
| `yaar review import <file> [--dry-run]` | imports new and newer reviews of pull requests of your projects; `--dry-run` only shows the list; imported reviews cost nothing here |
| `yaar review sync --project <name>` | with the project's YAAR server ([shared results](03-installation.md#sharing-reviews-in-a-team)): sends waiting reviews, fetches new ones of others, prints the last sync |
| `yaar gym measure <root> <rule> [--models <id,id>] [--runs <n>] [--parallel <n>] [--max-measurements <n>] [--all] [--no-push]` | measure a rule; the result goes to the rule branch through a pull request (chapter 7) |
| `yaar gym status [<root>]` | running and recent measurements |
| `yaar gym show <root> <rule> [--list]` | last or all results |
| `yaar gym classify <root> <rule> [--model <id>]` | propose level and severity |
| `yaar gym release <root> <rule> [--status draft\|observe\|released] [--model <id>] [--level <id>] [--severity critical\|major\|minor] [--reason <text>] [--no-commit] [--no-push]` | release or demote (`--reason`: why, for the commit message); through a pull request into the rule branch unless `--no-push` (then a local commit) |
| `yaar gym add-case <root> <rule> --name <n> --expect finding\|clean --file <path> --from <file> [--line <n>]` | add a test case from a local file |
| `yaar review prs --repo <url>` | open pull requests into the target branch |
| `yaar review run <root> --repo <url> --pr <id> [--rule <id> \| [--category <name>] [--status observe\|released] [--set <name>] [--all]]` | run the rules without a result for the current commit, with `--all` every rule (chapter 8) |
| `yaar review overview <root> --repo <url> --pr <id>[,<id>…] [--all] [--open]` | matrix of the saved reviews: pull requests × rules, one table per category, and the same as an HTML page; no model call (chapter 8) |
| `yaar review overview <root> --repo <url> --open` | open the page of the last overview in the browser |
| `yaar review show --repo <url> --pr <id> [--finding <n>] [--context <lines>]` | findings with code |
| `yaar review apply --repo <url> --pr <id> --finding <n>[,<n>] [--reason "<why>"]` | post findings as comments; one that is there already is not posted again |
| `yaar review false-positive <root> --repo <url> --pr <id> --finding <n> [--reason "<why it is wrong>"]` | wrong finding → good case with the reason |
| `yaar review missed <root> --repo <url> --pr <id> --rule <id> --file <path> [--line <n>]` | missed problem → bad case |
| `yaar review group <root> --repo <url> [--pr <id>] [--yes]` | group findings with one cause in the saved reviews that are not grouped yet; shows the cost, calls the model with `--yes` only; no rule runs (chapter 8) |
| `yaar review pipeline <root> [--repo <url>] [--pr <id>] [--category <name>] [--fail-on major\|critical\|minor\|none] [--no-comments]` | pull request check in the build pipeline: released rules, posts their findings, fails the build (chapter 14) |
| `yaar stats collect [--project <name>]` | move the usage notes of reviews into branch `yaar-stats` of the rule repository |
| `yaar stats show <root> [--since <yyyy-MM-dd>] [--json]` | per rule: reviews, applicable, findings, tokens, cost, marks (chapter 13) |
| `yaar report quality <root> [--from <date>] [--to <date>] [--open-prs] [--mine] [--review-new [--yes]]` | quality report over the saved reviews; `--review-new` reviews pull requests without a review first (chapter 13) |
| `yaar report effectiveness <root> [--from <date>] [--threads]` | rule effectiveness with decisions, precision, marks and readiness |
| `yaar report coverage <root> [--from <date>] [--to <date>] [--group <reviewer group>] [--mine]` | review coverage of the completed pull requests |
| `yaar report costs <root> [--planned-rules <n>] [--refresh]` | costs of execution and training of the whole team |
| `yaar report … [--format md\|json] [--out <file>]` | every report as Markdown (default) or JSON (costs: `csv`), on the screen or into a file |
| `yaar cache list` / `prune [--older-than <days>] [--max-size <GB>]` | local repository cache |

Exit codes: `0` success, `1` error or gate failed, `2` wrong usage (the usage is printed).

## Skills for your assistant

The skills and what to say to your assistant: [chapter 13](13-command-line.md#skills).

## Files and folders

All under `%LOCALAPPDATA%\yaar` unless set otherwise; nothing of it belongs into a repository.

| Path | Content | Other place |
|---|---|---|
| `projects.json` | your projects | `YAAR_PROJECTS` |
| `models.json` | endpoint, Copilot on/off, prices | `--models`, `YAAR_MODELS` |
| `keys\` | API key and results keys of shared results, encrypted for your Windows user | – |
| `results-servers.json` | YAAR server per project: address, project name there, confirmed certificate fingerprint (never the key) | next to `projects.json` |
| `rules\<project>` | working folders of cloned rule repositories | chosen per project |
| `cache\` | bare clones of code repositories (only changed files are read) | `--cache`, `YAAR_CACHE` |
| `reviews\` | saved review results (the latest per pull request, and in `history\` one per commit, at most 20), last overview per selection, overview page; `sync\` the last sync with the YAAR server per project | `YAAR_REVIEWS` |
| `gym-runs\` | status of running measurements | `--runs-dir`, `YAAR_GYM_RUNS` |
| `stats\outbox\` | usage notes of reviews, until `yaar stats collect` | `--stats`, `YAAR_STATS` |
| `stats\repos\` | small clones of the rule repositories' branch `yaar-stats` | `--stats`, `YAAR_STATS` |
| `stats\triage\repos\` | clones of the branch `yaar-stats` for the shared decisions on findings | `--stats`, `YAAR_STATS` |
| `logs\yaar-<yyyy-MM-dd>.log` | diagnostic log of manager, installer and command line, kept 30 days | `YAAR_LOGS` |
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
| `yaar.json` | gym models, default model, levels, severities, `stats`, `triage` (`shared`, `lineTolerance`), `grouping` (`enabled`, `model`; without a model the default model) |
| branch `yaar-stats`: `records/<yyyy>/<MM>/<time>-<id>.json` | usage notes of reviews, one file per review |
| branch `yaar-stats`: `triage/<repository>/pr<N>/<time>-<id>.json` | decisions on findings, one file per decision, with who decided |

## Environment variables

| Variable | Purpose |
|---|---|
| `YAAR_API_KEY` | API key (name changeable in `models.json`, `apiKeyEnv`) |
| `YAAR_COPILOT_TOKEN` | GitHub token for Copilot instead of the stored sign-in |
| `YAAR_AZDO_TOKEN` | personal access token for Azure DevOps instead of the Windows sign-in |
| `YAAR_PROJECTS`, `YAAR_MODELS`, `YAAR_CACHE`, `YAAR_REVIEWS`, `YAAR_GYM_RUNS`, `YAAR_STATS`, `YAAR_LOGS` | other places for the files above |
| `YAAR_GIT_TIMEOUT` | time limit of one git command in minutes, 1 to 1440; 30 when not set. Raise it when the first clone of a very large repository takes longer |

## Further technical documents

[rules.md](../rules.md) (rule format) · [gym.md](../gym.md) (test case format, gates) ·
[review.md](../review.md) · [model-access.md](../model-access.md) · [repo-cache.md](../repo-cache.md) ·
[decisions.md](../decisions.md)
