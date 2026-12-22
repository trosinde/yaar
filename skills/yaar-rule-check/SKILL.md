---
name: yaar-rule-check
description: Check existing YAAR rules against the best practices without measuring them – is a rule the right tool, does the model see what it needs, are the sections sharp, do the test cases fit. Use as the first look at existing rules ("check our rules", "is DEMO-001 a good rule?", "which rules should be an analyzer?") and as the last check after a rule was written or changed. Not for measuring (yaar-gym) and not for rewriting a rule that fails the gym (yaar-gym-improve).
---

# YAAR rule check

Reads rules and judges them against one list. Asks no model through YAAR, never pushes. The only thing it
changes and commits by itself: a rule that fails the check goes back to `draft`, with the reason in the commit message (step 6). Talk in the user's language; proposed rule text is English.

Two uses, same list:

- **Entry check** – existing rules, one, a category or all, before somebody works on them. Ends with what to do first.
- **Final check** – one rule that was just written or changed, before it is measured or released. Ends with "ready to measure" or
  the open points. The skills `yaar-new-rule`, `yaar-rule-discovery`, `yaar-improve`, `yaar-gym-improve` and `yaar-gym` call it so.

## Steps

1. **Rules.** Project from the user or `yaar projects`. In a final check the rule is known. In an entry check without a named rule show
   `yaar rules list --project <name>` as printed and ask: one rule, a category or all that are not deprecated. More than ten: work in
   groups of ten and show the table after each group.
2. **Format.** `yaar rules validate --project <name>`. An error in a rule is its first finding; go on with the rest of the list.
3. **Read** the rule file, its section in `evaluation/expected-findings.md` and, for the overlap, title and objective of the other rules
   of its category. Nothing else is needed.
4. **Judge** with the list below. Every point is **ok**, **weak** (works, but could be better) or **wrong** (the rule cannot do its job, or
   another tool should). Quote the words of the rule that show it. No quote, no finding: do not invent weaknesses to fill the
   table, a good rule has none. What you cannot judge – for example whether a path exists in the code repository you do not
   have – is an open question, not a finding.
5. **Show.** For several rules one table, worst first:

   | Rule | Result | Biggest point | Next step |

   Result is 🔴 when a point is wrong, 🟡 when one is weak, 🟢 otherwise. For one rule list only its points that are not ok, each
   with the quote, the reason in one sentence and the change as a diff.
   Next step is one of: nothing · change the text · add a case · replace by <tool> · merge with <rule>.
6. **Red goes back to draft.** For every 🔴 rule with status `observe` or `released`, without asking:
   `yaar gym release --project <name> <rule-id> --status draft --reason "<one English sentence: what is wrong>" --no-push`. It makes
   one local commit per rule, `Demote <id> to draft: <reason>`, so the team later sees why. When the rule file has uncommitted
   changes (`git status --porcelain <file>` in the rule folder), use `--no-commit` instead of `--no-push`, so that these changes do
   not end up in the commit, and say that the reason is not recorded yet. No names of people and no code in the reason. Only for a point that is wrong and quoted from the
   rule; never for 🟡, never for an open question. A draft stays a draft, a `deprecated` rule is not touched. A rule with a format error
   cannot be set, and YAAR does not run it anyway: say so. Then list the rules taken back, each with its old status, the
   quote and the reason, and say: this is a local commit, it counts for the team only after the user's push. If the
   user disagrees with a verdict, restore that rule's old status line in the file and nothing else, and commit that only when the user
   agrees.
7. **Change the text** only where the user agreed to, only the sections it concerns. Changing the text makes the last measurement outdated: say
   so, and for a `released` or `observe` rule recommend to measure it again (`yaar-gym`) before the change is pushed.

## The list

Only points 1 and 3 can be **wrong**, because only they mean that the rule cannot do its job or belongs elsewhere; the other points are at
most **weak**.

1. **Right tool.** Would an analyzer (count, naming pattern, missing attribute, forbidden call), an architecture test (dependencies
   between projects, namespaces, classes; cycles), a scanner (vulnerable packages, secrets in the repository) or the formatter decide it
   exactly? Then the point is wrong: name the tool, and the part that needs judgement and could stay a rule. Exception: the rule
   says itself that it bridges the time until that tool exists – then it is weak.
2. **One concern.** `Fail when` describes one problem, not several joined by "and". No other rule finds the same.
3. **The model sees it.** It gets the changed files that match `applies_to` as a diff with three lines around each change. It reads
   other files only with their exact path, 400 lines per call, at most 8 rounds; the names in a folder only when the rule names
   list_folder; it cannot search or find callers. Go through
   `Fail when` point by point: can it be decided from that? "Not used anywhere", "all callers", "consistent with the rest of the code"
   cannot.
4. **Reading is said out loud.** A rule that needs more than the changed lines says which file to read with read_file and
   what to compare with what. A search upwards for a file has a fixed file name, or
   lists the folder with list_folder and says which names count, and has a limit of steps. A list of file names under `Context` that
   list_folder could give is weak: it goes out of date.
5. **`applies_to`.** Only the files that matter; both sides when two files must fit together. Missing or `**/*` needs a reason.
6. **`Fail when`.** Each point leads to one line, and two reviewers would agree. "Clean", "good" or "appropriate" without a
   criterion is weak. Several findings with one cause are no weakness of the rule: YAAR groups them after the review.
7. **`Do not flag`.** Names the look-alikes that are fine; a reading rule also says not to guess about code it did not read.
8. **`Context`.** Short and true; no links the model would have to open, no `<path: …>` left open. Paths are to be confirmed.
9. **Cases.** At least one bad and one good case, the good one close to the bad one. A rule that reads files outside `applies_to` has a
   case from a pull request.

## Rules

- Never change `model`, `level` or `severity`, and `status` only as in step 6; retiring a rule is the user's own edit. The way back up is
  always the same: improve, check again, measure, release.
- The check says whether a rule is well built, not whether it hits. That shows only the gym; say so when the result is 🟢.
- When you wrote the rule in this session, judge it as if somebody else had: read the file again instead of trusting what you meant.
- If a command reports that the rule folder is on another branch, tell the user to switch it; never switch it yourself.
