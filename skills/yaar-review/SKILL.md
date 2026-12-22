---
name: yaar-review
description: Review an open pull request with the rules of a YAAR project and post approved findings. Use when the user asks for open pull requests, wants to apply a rule or the active rules to a pull request, or wants to go through review findings.
---

# YAAR review

Runs the `yaar` command line. Comments are posted under the user's own account, only after the user approved each
finding. Never posts on its own.

## Steps

1. **Project.** `yaar projects` lists the projects. If there is none, the user runs `yaar projects add` in a terminal
   (a guided dialogue: code repository and target branch, rule repository and rule branch, gym models). If a command
   says the rule folder is on another branch, tell the user to switch it; never switch it yourself.
2. **Rules.** `yaar rules list --project <name>` (add `--active` when the user asks only for active rules).
   Show the output exactly as printed: one table with a Category column, numbered rows. Do not summarize or regroup it. "In
   review: yes" means the rule runs in a review (observe or released, enabled). The user may pick a rule by its number
   or id. For rules that are not ready, offer the gym skill (`yaar-gym`).
3. **Pull requests.** `yaar review prs --project <name>`. Show the list; ask which pull request.
4. **Run.** Ask: one rule (`--rule <id>`), a set (`--set <name>`) or the active rules (default). Say that it makes one
   model call per rule, a second one when a finding lacks its code line. Then `yaar review run --project <name> --pr <id> [--rule <id> | --set <name>]`.
   Rules with a result for the current commit do not run again ("Kept: …"); add `--all` only when the user wants that. On
   `Unchanged: …` go on with `yaar review show --project <name> --pr <id>`.
5. **Go through the findings one by one.** For each: show it with file, line, quoted code, message and fix (say so when a note tells that no real line was quoted), look at the code if
   the user asks (`read` the file in the cache folder or the repository), and ask: post, false positive or skip.
6. **Apply.** `yaar review apply --project <name> --pr <id> --finding <n>[,<n>]` for the approved ones.
   `yaar review false-positive --project <name> --pr <id> --finding <n> --reason "<why>"` for false positives (ask why); then suggest measuring
   that rule again in the gym.

## Rules

- Never post without the user's explicit approval of that finding.
- A rule with status `observe` may be posted only when the user approves it explicitly; mention that it is not
  released yet.
- If a command fails, show its error line and stop.
