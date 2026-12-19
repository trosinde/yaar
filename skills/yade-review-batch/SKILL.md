---
name: yade-review-batch
description: Run all open pull requests of a YADE project against the rules of a category and status in one go - one confirmation, one review per pull request without asking, nothing posted, result as one matrix of pull requests and rules per category. Use when the user wants to check all open (active) pull requests, or a list of them, against a category or the released rules ("run the open pull requests of demo against the code rules", "check all active PRs with the released rules").
---

# YADE review batch

Runs the `yade` command line, one pull request after the other, in the foreground. Never posts a comment in the batch;
posting is `yade-review`, finding by finding, after the user's approval. For one pull request with discussion use
`yade-review`; to try a rule that is not in review use `yade-improve`.

## Steps

1. **Project.** If the user names no project, run `yade projects` and ask which one. If a command says the rule folder
   is on another branch, tell the user to switch it; never switch it yourself.
2. **Filters, in this order.** Take what the user already said; ask only for what is missing, in one question.
   1. **Category** – one category of `yade rules list --project <name> --active`, or all.
   2. **Status** – observe and released (default), only `released` or only `observe`.
   3. **Pull requests** – all open ones into the target branch (`yade review prs --project <name>`), or the ids the
      user names. For a period ("since November") take the ids from that list; its last column is the creation date.
   Show the matching rules as rows of the rule table (unchanged, Markdown) and the pull request list. If no rule
   matches, say so, offer `yade-gym` for rules that are not ready and stop. If there is no open pull request, say so
   and stop.
3. **One confirmation for the whole batch.** One sentence: how many pull requests, how many rules, the most model
   calls (pull requests × rules; a rule with no applicable file costs nothing, so it is usually less). Ask once:
   start? After the yes, do not ask again until the batch is done.
4. **Per pull request, in order:**
   `yade review run --project <name> --pr <id> [--category <c>] [--status <s>]`, in the foreground. Show only one
   line per pull request: `[2/4] #42 Add order worker · 3 findings · 0.006 USD` (or `· error: <error line>`). Do not
   show the findings here. If an error concerns everything (network, sign-in, token, model source, settings) or two
   pull requests in a row fail, stop the batch and go to step 5 with what is done.
5. **Result.** `yade review overview --project <name> --pr <id>,<id>,…` (only what needs attention; add `--all`
   when the user asks for the full matrix). Its output **is** the answer: copy it completely and exactly as printed,
   from "Review overview" to the link "Open the overview in the browser", as Markdown and not in a code block, so the
   tables and the link work. One table per category is right, do not merge them. Then one line: "Details: say 'open
   the overview', 'show #42', 'show #42 DEMO-003', 'go through #42' or 'full matrix'."
6. **Details only on request.**
   - "show #<id>" → `yade review show --project <name> --pr <id>`
   - "show #<id> <rule>" → `yade review show --project <name> --pr <id> --finding <n>` for the findings of that rule
   - "open the overview" → `yade review overview --project <name> --open` (without `--pr`: the page of the last
     overview)
   - "full matrix" → the same `overview` with `--all`
   - "go through #<id>" → continue with `yade-review` at its step 5 (post / wrong / skip, finding by finding)

## Rules

- **Never build the result yourself**: no script or loop, no output collected in files, no table, count or summary of
  your own. However many pull requests there are: one `yade review run` per pull request, then `yade review overview`
  once. If `yade` does not know `overview`, say that the installed version is too old and stop.
- Never run `yade review apply` in the batch; never post without the user's explicit approval of that finding.
  Findings of rules marked `ᵒ` (observe) are not released yet: say so before posting one.
- One pull request at a time.
- Never change a rule, its status or its cases in the batch; wrong findings are handled later in `yade-review`
  (`yade review false-positive … --reason "<why>"`; ask why).
