---
name: yade-improve
description: Improve an existing YADE rule on a real pull request without posting anything. Use when the user wants to try, improve or tune a rule that exists (draft included) on a pull request ("try DEMO-001 on PR 1234", "improve the rule on this pull request", "why did the rule flag this?"). Not for writing a new rule.
---

# YADE rule improvement

Runs the `yade` command line. In this skill nothing is ever posted to the pull request: never run `yade review apply`.
Posting belongs to the review skill (`yade-review`) after the rule is released.

## Steps

1. **Project and rule.** If the user names no rule, run `yade rules list --project <name>`, show it exactly as
   printed and let them pick by number or id. Any status works here, draft included.
2. **Pull request.** If the user names none, run `yade review prs --project <name>`, show the list, ask which one.
3. **Run.** `yade review run --project <name> --pr <id> --rule <rule-id>`. One model call; say so before running.
4. **Show the findings.** `yade review show --project <name> --pr <id>`. Print its output exactly as printed: per
   finding a heading, the fix, and the code with the finding line marked `>>`. Do not summarize or shorten it.
5. **Judge one by one.** For each finding ask: correct, wrong, or skip.
   - wrong: ask in one question why, then `yade review false-positive --project <name> --pr <id> --finding <n>
     --reason "<the user's words>"` (becomes a good case with the reason in `evaluation/feedback/<rule-id>/`).
6. **Missed problems.** Ask whether the rule missed something in this pull request. If yes, get file and line from the
   user, then `yade review missed --project <name> --pr <id> --rule <rule-id> --file <path> --line <n>` (becomes a bad
   case).
7. **Improve the rule.** Read the `reason` lines in `evaluation/feedback/<rule-id>/`: they say why findings were wrong
   and are the best source for `Do not flag`. Propose a concrete change to the rule text (Instructions, Fail when, Do not flag) for what was
   wrong or missed; the user decides. Edit the rule file only after the user agreed. Then go back to step 3.
8. **Done.** When the user is satisfied, offer the gym (`yade-gym`): measure with the new cases, classify, release.
   Only a released or observe rule is posted, through `yade-review`.

If a command reports that the rule folder is on another branch, tell the user to switch it; never switch it yourself.
