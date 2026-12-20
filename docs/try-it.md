# Try it: one guided pass

One pass through YAAR on a Windows machine with real models and a real Azure DevOps project. Each step names the
command and what you should see. Use a copy of `demo` as rule repository first; then repeat with your own rules.

Nothing in this pass writes to a remote repository except step 9, and only for the finding you choose.

## 0. Prepare (once)

1. git 2.44 or newer. Unpack the release zip (e.g. `%LOCALAPPDATA%\Programs\yaar`) and run `yaar setup` there: skills
   for OpenCode and Copilot CLI, model endpoint, first project (you can also add it in step 7), PATH.
   Without a release: .NET 10 SDK, `dotnet build`, and `function yaar { dotnet run --project src/Yaar.Cli -- @args }`.
2. `yaar --version` shows version, commit, build time and the path of the running yaar.exe (so a stale copy on the PATH is visible).
3. Model settings `%LOCALAPPDATA%\yaar\models.json` (written by setup; see `docs/model-access.md`): add prices for the
   models you want to compare.
4. API key: `yaar models key set` and paste the key (stored encrypted), or set `YAAR_API_KEY`.
5. Azure DevOps: on the company network the Windows sign-in is used; otherwise set `YAAR_AZDO_TOKEN`.
6. Rule repository: copy `demo` (in the zip) to e.g. `C:\yaar-try\rules`, then `git init`, `git add -A`, `git commit -m start`
   inside it (the release step commits there). In `yaar.json` set `gym.models` to two or three model ids from step 2.
7. Project: `yaar projects add` and answer: name `try`, the repository URL, the target branch, Enter for a local
   rule folder, `C:\yaar-try\rules`, rule branch, Enter to save.

## 1. Models

`yaar models list` — one line per model with limits and your price. Unknown price shows `no price`.

## 2. Rules

`yaar rules list --project try` — one table with a Category column; DEMO-001: status `draft`, in review `no`, cases `1 / 2`, next `measure`.

## 3. Measure

`yaar gym measure DEMO-001 --project try` (about models × 3 cases × 5 calls). You see one line per model with five
boxes per case, percent, gate 1, cost, time, then `Proposal: <model>` and the result file.

If no model passes: open the result file, change the rule text (Instructions, Fail when, Do not flag), measure again.

## 4. Classify

`yaar gym classify DEMO-001 --project try` — proposal for level and severity, reason, similar rules (one call).

## 5. Release

`yaar gym release DEMO-001 --project try --status observe` — `Release DEMO-001 as observe with <model> …` and a local
commit in `C:\yaar-try\rules` (check with `git log -1`). Refused if a gate failed; the message says why.

## 6. Rules again

`yaar rules list --project try` — DEMO-001 is now `observe`, in review `yes`, next `release when it held up`.

## 7. Pull requests

`yaar review prs --project try` — open pull requests of the repository.

## 8. Review

`yaar review run --project try --pr <id>` — runs the active rules (DEMO-001 is now observe); or
`--rule DEMO-001`. Numbered findings with fix, cost, the saved file.

## 9. Post one finding (writes to Azure DevOps)

`yaar review apply --project try --pr <id> --finding 1` — `Posted [1] …`; the comment appears on the file line in the
pull request, under your name. Delete it there afterwards if it was only a test.

## 10. False positive

`yaar review false-positive --project try --pr <id> --finding <n>` — adds a good case to
`evaluation/expected-findings.md`; measure again (step 3) to see whether the rule still passes gate 2.

## In OpenCode

`yaar setup` put the skills `yaar-rules`, `yaar-improve`, `yaar-gym`, `yaar-gym-results` and `yaar-review` into `~/.agents/skills`, where OpenCode and Copilot CLI find
them. Ask: "show my YAAR projects", "measure DEMO-001", "review pull request 42 with the active rules".
