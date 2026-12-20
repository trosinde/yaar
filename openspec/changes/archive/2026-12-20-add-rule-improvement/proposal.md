# Proposal: add-rule-improvement

## Why
The owner wants to develop a rule on a real pull request before anything is posted: see the findings of the rule
directly in the prompt, with the code line highlighted, judge them, turn mistakes into test cases, improve the rule and
run again. Today `review run` lists findings as one line each and the agent describes the code in its own words.

## What Changes
- `yade review show`: the findings of the saved review with the code around each line from the source commit, the
  finding line marked `>>`. Posts nothing.
- `yade review missed`: a problem the rule did not find becomes a bad case of the pull request.
- `yade review run` with only draft rules says "Rule improvement: nothing is posted" and points to show,
  false-positive and missed instead of apply.
- New skill `yade-improve`: rule, pull request, run, show unchanged, judge, missed, improve, repeat, then gym. It never
  runs `apply`.

## Impact
`src/Yade.Cli/ReviewCommand.cs`, `ProjectsCommand.cs` (`--project` for missed), `CommandLine.cs`, new skill,
`docs/review.md`, `docs/try-it.md`, decision 29, tests.
