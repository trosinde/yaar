# Design: add-guided-project-setup

## D1 Dialogue on the command line

What the user sees (answers after the colon; `[...]` is the default taken with Enter):

```text
> yade projects add

New YADE project. Empty answer or Ctrl+C cancels; nothing is saved before the summary.

Project name: orders
1/4 Source code
  Azure DevOps repository URL: https://devops.example.local/tfs/DefaultCollection/Demo/_git/orders
  Checking access ... ok (Windows sign-in), default branch main, 3 open pull requests
  Target branch – only pull requests into this branch are reviewed [main]: main
2/4 Rule repository
  Git URL of the rule repository, or Enter for a local folder: https://devops.example.local/tfs/DefaultCollection/Demo/_git/review-rules
  Checking access ... ok, branches: main, develop
  Rule branch [main]: main
  Working folder for the rules [C:\Users\me\AppData\Local\yade\rules\orders]:
  Cloning ... ok, on main (a1b2c3d)
  Checking rules ... 12 rules: 3 released, 2 observe, 7 draft; 0 errors; 9 with test cases
3/4 Models for the gym
  Models of yade.json in the rule repository: model-b, model-c
  Keep them? [Y/n]: Y
4/4 Summary
  Name           orders
  Code           https://devops.example.local/tfs/DefaultCollection/Demo/_git/orders
  Target branch  main
  Rules          https://devops.example.local/tfs/DefaultCollection/Demo/_git/review-rules
  Rule branch    main
  Rule folder    C:\Users\me\AppData\Local\yade\rules\orders
  Gym models     model-b, model-c
  Save? [Y/n]: Y
Saved in C:\Users\me\AppData\Local\yade\projects.json.

Next: yade rules list --project orders     (which rules need cases, measuring or release)
      yade review prs --project orders     (open pull requests into main)
```

Wrong answers are asked again with the reason, e.g.
`Not accepted: no access (401). Set YADE_AZDO_TOKEN or check the Windows sign-in.` or
`Not accepted: branch 'mian' not found; branches: main, develop`.

## D2 Questions and checks

| Step | Question | Check | Default |
|---|---|---|---|
| – | Project name | letters, digits, `-`, `_`; existing name: "update it? [y/N]" | – |
| 1 | Repository URL | Azure DevOps URL form; API call lists branches (shows sign-in used) | – |
| 1 | Target branch | exists in the repository | repository's default branch |
| 2 | Rule repository URL or Enter | git URL; `git ls-remote` lists branches | – (Enter = local folder) |
| 2 | Rule branch | exists | `main`, else the remote's default |
| 2 | Working folder (URL given) | empty or missing → clone; existing clone of the same URL → fetch and check out | `%LOCALAPPDATA%\yade\rules\<name>` |
| 2 | Local folder (no URL) | git work tree; rule branch from its current branch | current directory |
| 2 | (no question) | `rules validate` summary; errors are shown, not blocking | – |
| 3 | Gym models | keep `gym.models` of `yade.json`, or choose by number from `yade models list` | keep |
| 4 | Save | – | Yes |

The model step writes `yade.json` in the rule folder only when the user changes the models; it says that the change is
not committed. The API key, endpoint and prices are `yade setup`, not part of a project.

## D3 Stored project

```json
{ "name": "orders",
  "repository": "https://…/_git/orders", "branch": "main",
  "rules": "C:\\…\\rules\\orders", "rulesRepository": "https://…/_git/review-rules", "rulesBranch": "main" }
```

Old entries without branches stay valid: `branch` falls back to the repository's default branch, `rulesBranch` to the
folder's current branch.

## D4 Branches in use

- `yade review prs --project` asks Azure DevOps only for pull requests into `branch`.
- Every command with `--project` checks the rule folder first: on another branch than `rulesBranch` it stops with
  `rule folder is on 'develop', project expects 'main': git checkout main`. It never switches branches itself.
- `yade gym release` commits on the rule branch (because of the check above).
- `yade projects sync <name>` fetches the rule repository and fast-forwards the rule branch (no merge, no push).

## D5 Without dialogue

`yade projects add <name> --repo <url> --branch <b> (--rules-repo <url> | --rules <folder>) [--rules-branch <b>]`
does the same checks and saves without asking. Without `--branch` the repository's default branch applies. Used by tests,
scripts and later the tray.

## D6 Tests

The dialogue reads from a `TextReader` and writes to a `TextWriter`; tests feed answers line by line against the fake
Azure DevOps API and local `file://` git repositories (branches created in the test). No network.
