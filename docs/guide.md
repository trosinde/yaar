# YADE guide

The common path from setup to a rule that gates pull requests. Options and details: [rules](rules.md),
[gym](gym.md), [review](review.md), [model access](model-access.md), [repository cache](repo-cache.md).

```text
draft ─► improve on a PR ─► measure ─► release observe ─► real PRs ─► release released ─► pipeline (planned)
```

In OpenCode or Copilot CLI the same steps run through skills; the sentence to ask is given per step.

## 1. Set up

```text
yade setup                     skills, API key, model endpoint, model check, first project, PATH
yade --version                 version, commit and path of the running yade.exe
yade projects edit <project>   change code repository, target branch, rule repository, rule branch, models
```

Restart OpenCode after `yade setup`. Without prices in the model settings file costs show as `unknown`.

## 2. See the rules

```text
yade rules list --project <project>
```

Ask: "show the rules of <project>". One table per category; "In review: yes" = enabled and `observe` or `released`.

| Status | Local review | Comments | Pipeline |
|---|---|---|---|
| `draft` | only with `--rule` | never | no |
| `observe` | yes | by hand only | no |
| `released` | yes | yes | yes (planned) |

## 3. Improve a rule on a pull request

```text
yade review run --project <project> --pr 15446 --rule API-001
yade review show --project <project> --pr 15446
yade review false-positive --project <project> --pr 15446 --finding 2
yade review missed --project <project> --pr 15446 --rule API-001 --file src/A.cs --line 40
```

Ask: "try API-001 on pull request 15446". Nothing is posted. Wrong findings become good cases, missed problems bad
cases; change the rule text and run again.

## 4. Measure

```text
yade gym measure API-001 --project <project>
yade gym show API-001 --project <project>
yade gym status
```

Ask: "measure API-001", "show the gym results of API-001". Gate 1: every bad case found in 4 of 5 runs. Gate 2: no
finding on a good case. The proposal is the cheapest model that passes.

## 5. Release

```text
yade gym classify API-001 --project <project>
yade gym release API-001 --project <project> --status observe --level L2 --severity major
git -C <rule folder> push
```

Ask: "release API-001". Release commits rule and result in the rule repository; you push. Use `observe` first for a
trial on real pull requests: findings are not posted automatically and the pipeline ignores the rule. When it held up
without false positives:

```text
yade gym release API-001 --project <project> --status released
```

## 6. Review and give feedback

```text
yade review prs --project <project>
yade review run --project <project> --pr 15446
yade review apply --project <project> --pr 15446 --finding 1,3
```

Ask: "review pull request 15446". All `observe` and `released` rules run; you confirm finding by finding, `apply` posts
the confirmed ones as comments under your account.

## 7. Pipeline gate (planned)

Agreed design, built with roadmap item 10:

- The pipeline runs `yade` with **only `released` rules** and posts findings as comments.
- The build fails on **`critical` or `major`** findings; `minor` ones are comments only.
- In Azure DevOps: a pull request pipeline on the code repository, the API key as secret variable, and a branch policy
  on the target branch with Build validation set to **Required**, so a red build blocks the merge.

The exact command and a pipeline template come with that change.
