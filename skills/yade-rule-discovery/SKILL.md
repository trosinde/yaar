---
name: yade-rule-discovery
description: Find new YADE rules in the review comments of chosen people – collect the comments, group them into candidates, check them against the existing rules, write the chosen ones as English drafts with test cases and measure them. Use when the user wants rules from review comments ("find rules in our review comments", "what do our architects keep commenting on", "Find candidates" from the manager). Not for one rule from one guideline (yade-new-rule) or for improving a rule (yade-gym-improve).
---

# YADE rule discovery

Rule development from review comments (change add-rule-discovery, decision 64). Collecting is deterministic and done
by the `yade` command line; this skill reads and groups the comments. Talk in the user's language; write rules, the
protocol and every file in English. Never commit or push.

## Steps

1. **Frame.** Project (`yade projects` if none is named), period (default 12 months). Show the chosen people from
   `discovery.reviewers` of `yade.json` by name and ask the user to confirm them or name others for this run. If the
   list is empty, point to the manager (Train › New rules) or `yade rules discover reviewers --project <name>` and stop.
2. **Collect.** When the manager has not collected already (its prompt names the file), run
   `yade rules discover collect --project <name> [--from <date>] [--reviewers <id,id>] [--since-last]`. It prints how
   many comments it kept, the file (`comments.jsonl`, one JSON object per line: pullRequest, thread, file, line,
   sourceCommit, status, text, published) and the estimate in tokens and USD. **Show the estimate and wait for a yes**
   before you read the comments.
3. **Read.** Read the file in packages of about 50 comments. For each comment write one English sentence "which
   problem", a category from `templates/categories.md` and a level proposal (L1–L4). Drop questions, praise and
   discussion. German and English comments about the same problem belong to the same candidate.
4. **Group.** Merge the same problem into one candidate.
5. **Check against the rules.** `yade rules list --project <name> --plain` and the rule texts: a candidate an existing
   rule covers gets no new rule – note "covered by <rule id>: add these comments as cases" for `yade-gym-improve`.
   Read `evaluation/discovery.md` of the rule repository: candidates rejected before are not proposed again.
6. **Show.** One table, most comments first:

   | # | Candidate | Comments | PRs | of them fixed | Level | Category | Covered by |

   A candidate needs at least `discovery.minComments` comments (default 3) in `discovery.minPullRequests` pull
   requests (default 2) of `yade.json`; the others go into a second, short list "single cases". Thread state "fixed"
   is the strongest signal: the author changed the code.
7. **The user chooses.** Nothing is written without a choice.
8. **Write the rule.** For each chosen candidate follow `yade-new-rule` (template, category, next free id, English,
   `status: draft`, objective, pass when, fail when, do not flag). Show it as a diff and write it only after a yes.
   `sources` says "review comments, <period>" – never a name.
9. **Test cases.** Take the one to three clearest comments (prefer "fixed", with file and line). Check out the commit
   before the fix with `yade cache checkout <repository url> <branch> <sourceCommit>` and add the case with
   `yade gym add-case --project <name> <rule-id> --name "review: PR <id> thread <id>" --expect finding --file <path> --from <file in the worktree> --line <n>`.
   Where the fixed state is at hand, add it with `--expect clean`. A comment's text stays in its language in the
   case's baseline; never put a name in a case.
10. **Measure.** Ask with the number of model calls, then `yade gym measure --project <name> <rule-id>` (cheapest
    model first). Below 4 of 5: offer `yade-gym-improve`.
11. **Protocol.** Append to `evaluation/discovery.md` of the rule repository (English): date, period, and per
    candidate the decision – created as rule X, rejected with the reason, or covered by Y. Only pull request and
    thread ids, never comment texts or names.

## Rules

- No evaluation by person: no counts per reviewer or per author, no names in tables, rules, cases or the protocol. The
  people only choose which comments are read.
- Comment texts stay on this computer and in the model call; the rule repository gets only your own wording and ids.
- A new rule is always a draft. `released` only once the other architects carry it.
- Keep answers short and tabular.
