# Proposal: change-finding-code-reference

## Why

Owner request of 19.12.2026 after looking at findings of several rules: they say much about the rule and too little about the code.
It does not become clear why the rule applies at this place and what should change.

## What Changes

- The prompt asks for three things per finding: the quoted line, why this place breaks the rule, the concrete change. The rule itself is
  only linked. It stands centrally after the rule, so no rule is edited.
- A check without a model: the line stands in the file, message and fix are there and name something of the code around the line. The
  line number follows the quote.
- When something is missing the model is asked exactly once more, for these findings only.
- The comment, the command line and the overview page show the quoted line. A finding without a real line is kept and marked.
- Measurements know the version of the prompt. "Measure untested and outdated" takes rules measured with an older one along.
- The template for new rules asks for the same three things.

## Impact

- New capability `finding-code-reference`. Core (`CodeReference`, `RuleCall`, `GymMeasure`, `Reviewer`), `TrainService`, `ProjectService`,
  command line, manager (finding, rules page), skills, manual chapters 01, 06, 07, 08, 13.
- Cost: one more model call for an answer with an incomplete finding; none for answers without findings.
- Boards: no new screen.
- Owner after the release: measure all rules again (decision 80).
