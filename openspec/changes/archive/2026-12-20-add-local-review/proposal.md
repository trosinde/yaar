# Proposal: add-local-review

## Why

Trained rules must be usable on real pull requests from OpenCode and Copilot CLI: list the open pull requests, apply
one rule, a set or the active rules to one of them, go through the findings and post the right ones (concept section
4, decisions 20 and 21). The owner wants to test the whole chain in one go, so this change comes before rule
discovery (decision 24), and projects can be set up once (decision 25).

## What Changes

- Projects per user in `projects.json` (local, never in a repository): name, Azure DevOps repository, rule folder.
  `yade projects [add|remove]`; `--project <name>` replaces the rule folder and `--repo` in every command.
- `yade rules list <root>`: every rule with status, level, severity, number of bad and good cases, last measurement
  and the next step (add cases, measure, release, active).
- Azure DevOps (Server) access through its REST API: personal access token from `YADE_AZDO_TOKEN`, else the Windows
  sign-in. Pull request list, pull request details, comment threads on a file line.
- `yade review prs`, `yade review run <root> --pr <id> [--rule <id> | --set <name>]`: the change is
  `git diff <merge base> <source>` from the repository cache, limited to `applies_to`; one model call per rule with
  the same prompt as the gym; numbered findings, saved locally.
- `yade review apply --pr <id> --finding 1,3`: posts the chosen findings as comments under the user's own account;
  refused when the pull request changed since the review.
- `yade review false-positive <root> --pr <id> --finding <n>`: adds a pull request case (`expect: clean`) to the
  rule's test cases; no code is copied.
- Review skill for OpenCode and Copilot CLI, and a guided test walkthrough `docs/try-it.md`.

## Impact

- New capability `local-review`; uses `rule-format`, `model-access`, `repo-cache`, `gym-measure`, `gym-release`.
- `Finding` gets an optional `fix`.
- Release package and `yade setup` (skills into OpenCode) follow as `add-release` (decision 26).
