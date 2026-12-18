# Proposal: add-guided-project-setup

## Why

A project tells YADE where the code comes from, which branch it cares about, which rules apply and from which branch
of the rule repository. Today `yade projects add` needs a repository URL and a rule folder as options and knows
nothing about branches. The owner wants one guided dialogue that asks for everything a project needs, checks each
answer at once and ends with a working project (decision 27).

## What Changes

- `yade projects add` without options runs a guided dialogue in four steps: source code, rule repository, gym models,
  summary. Every answer is checked before the next question; a wrong answer is asked again with the reason.
- A project gets two branches: the **target branch** of the code (only pull requests into it are reviewed) and the
  **rule branch** (the rules of that branch apply; releases commit there).
- The rule repository can be given as a git URL (cloned into a working folder) or as an existing local folder.
- `yade projects edit <name>` runs the same dialogue with the current values as defaults; `yade projects show <name>`
  prints one project.
- Every question also exists as an option, so scripts and the tray can add a project without a dialogue.
- `yade review prs` lists only pull requests into the target branch; commands with `--project` check that the rule
  folder is on the rule branch.
- The alias `yade project` is not offered; the command is `yade projects`.
- No local clone of the code: YADE fetches pull requests into its repository cache (change `add-repo-cache`).

## Impact

- Capability `local-review` (projects): `projects.json` gets `branch`, `rulesRepository`, `rulesBranch`.
- Replaces the project part of pull request #15 (guided setup); its endpoint and model-check parts stay separate.
