---
name: yaar-rule-discovery
description: Find new YAAR rules in the review comments of chosen people – collect the comments, group them into candidates, check them against the existing rules, write the chosen ones as English drafts with test cases and measure them. Use when the user wants rules from review comments ("find rules in our review comments", "what do our architects keep commenting on", "Find candidates" from the manager). Not for one rule from one guideline (yaar-new-rule) or for improving a rule (yaar-gym-improve).
---

# YAAR rule discovery

Rule development from review comments (change add-rule-discovery, decision 66). Collecting is deterministic and done
by the `yaar` command line; this skill reads and groups the comments. Talk in the user's language; write rules, the
protocol and every file in English. Never commit or push.

## Steps

1. **Frame.** Project (`yaar projects` if none is named), period (default 12 months). Show the chosen people from
   `discovery.reviewers` of `yaar.json` by name and ask the user to confirm them or name others for this run. If the
   list is empty, point to the manager (Train › New rules) or `yaar rules discover reviewers --project <name>` and stop.
2. **Collect.** When the manager has not collected already (its prompt names the file), run
   `yaar rules discover collect --project <name> [--from <date>] [--reviewers <id,id>] [--since-last]`. It prints how
   many comments it kept, the file (`comments.jsonl`, one JSON object per line: pullRequest, thread, file, line,
   sourceCommit, status, text, published) and the estimate in tokens and USD. **Show the estimate and wait for a yes**
   before you read the comments.
3. **Read with YAAR.** Run `yaar rules discover analyze --project <name>`: it prints the number of model calls and the
   estimate. **Show the estimate and wait for a yes**, then run it again with `--yes`. YAAR reads the comments in
   packages of 50 with the project's model access, writes one English problem sentence per comment, groups equal
   problems, checks them against the rules and leaves out what `evaluation/discovery.md` lists as skipped (change
   add-comment-analysis, decision 118). Do not read `comments.jsonl` yourself.
4. **Candidates.** `yaar rules discover candidates --project <name>` prints the result: new rules (above the thresholds),
   candidates an existing rule covers, single comments. Keys are `c1`, `c2`, …
5. **Check.** A line that ends with `better: an analyzer` (or an architecture test, a scanner) names a problem another tool
   finds exactly. Say so for each of these before the user chooses, with the reason, and recommend no draft; look at the
   others with the same question, the hint can be missing or wrong. The user may still want the rule.
   Look at the covered ones and the new ones together with the user; a candidate an existing rule covers
   gets no new rule – `yaar rules discover cases --project <name> --candidates <keys>` adds a synthetic case to that rule.
6. **Show.** One table, most comments first:

   | Key | Candidate | Comments | PRs | of them fixed | Level | Category | Covered by |

   A candidate needs at least `discovery.minComments` comments (default 3) in `discovery.minPullRequests` pull
   requests (default 2) of `yaar.json`; the others are "single comments". Thread state "fixed" is the strongest signal:
   the author changed the code.
7. **The user chooses.** Nothing is written without a choice.
8. **Write the rule.** `yaar rules discover create --project <name> --candidates <keys>` writes one English draft per
   chosen candidate (next free id of the category, `status: draft`, `sources` "review comments (rule discovery,
   <date>)", never a name) with one synthetic bad and one synthetic good case. Show each draft as a diff and
   run the final check with `yaar-rule-check`. A `<path: …>` in the draft is a question to the user: fill it in before measuring. `yaar rules discover skip --project <name> --candidates <keys>` notes
   rejected ones in `evaluation/discovery.md`, so they do not come back.
9. **Test cases.** Add the one to three clearest comments (prefer "fixed", with file and line) as pull request cases
   when the user wants real cases besides the synthetic ones: check out the commit and use `yaar gym add-case`; never
   put a name in a case. A draft that reads a file outside `applies_to` needs at least one of them: a synthetic case does
   not have that file.
10. **Measure.** Ask with the number of model calls, then `yaar gym measure --project <name> <rule-id>` (cheapest
    model first). Below 4 of 5: offer `yaar-gym-improve`.
11. **Protocol.** Append to `evaluation/discovery.md` of the rule repository (English): date, period, and per
    candidate the decision – created as rule X, rejected with the reason, or covered by Y. Only pull request and
    thread ids, never comment texts or names.

## Rules

- No evaluation by person: no counts per reviewer or per author, no names in tables, rules, cases or the protocol. The
  people only choose which comments are read.
- Comment texts stay on this computer and in the model call; the rule repository gets only your own wording and ids.
- A new rule is always a draft. `released` only once the other architects carry it.
- Keep answers short and tabular.
