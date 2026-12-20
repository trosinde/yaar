# Design: add-local-review

## D1 Projects

`projects.json` in the local application data folder (or `YAAR_PROJECTS`):
`{ "projects": [ { "name": "demo", "repository": "https://<server>/<collection>/<project>/_git/<repo>", "rules": "C:/rules/demo" } ] }`.
`--project <name>` is expanded before a command runs: `rules`/`gym` get the rule folder as `<root>`, `review` gets
`--repo` (and the rule folder for `run` and `false-positive`). Names are matched without case.

## D2 Azure DevOps

Repository URL `https://<server>/<collection path>/<project>/_git/<repository>`. REST API version 7.0 (`--api-version`
for older servers). Sign-in: `YAAR_AZDO_TOKEN` as basic authentication with an empty user, else
`UseDefaultCredentials` (Windows sign-in, Azure DevOps Server on premises). The token is never printed.
The clone URL comes from the pull request (`repository.remoteUrl`) and goes to the repository cache, which uses the
git credential helper.

## D3 Review

Rules: `--rule` (any status, must be enabled), else `--set` (enabled, observe or released), else all enabled rules
with status observe or released. The target commit is fetched, the source commit checked out; the change is
`git diff <merge base> <source>` limited per rule to `applies_to`; a rule without matching files is skipped. The
prompt is `GymMeasure.SystemPrompt`, so a rule runs in review as it was measured. Findings are sorted by severity,
rule, file, line and numbered from 1. A failed call is listed as an error for that rule; the others still run.

## D4 Saved review and apply

The result goes to `<LocalApplicationData>/yaar/reviews/<repo key>-pr<id>.json` (or `--reviews`, `YAAR_REVIEWS`).
`apply` loads it, compares the pull request's current source commit with the reviewed one (refuses when it moved) and
posts one comment thread per finding on its file and line:
`**[major | L2] DEMO-001 No silent catch**`, message, `**Fix:** …`, `_YAAR · rule DEMO-001 at <rules commit>_`.

## D5 False positive

Adds a case `good: false positive in pull request <id> <file>:<line>` with `expect: clean`, `repo` (clone URL),
`ref` (source branch), `base` (merge base), `head` (source commit), `file`. The gym measures it like any pull request
case.

## D6 Skill and walkthrough

`skills/yaar-review/SKILL.md`: list projects and pull requests, ask which rules, run, go through the findings one by
one (post, false positive, skip), apply the chosen ones. `docs/try-it.md`: one guided pass through all commands with
the expected output.
