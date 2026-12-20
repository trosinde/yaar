# Design: change-finding-code-reference

- **D1 One place.** The texts are asked for at the end of `GymMeasure.SystemPrompt`, after the rule, and win over its section
  "Finding". Editing every rule would cost a new training and drift apart.
- **D2 One correction, no loop.** An open loop makes cost and time unpredictable. One second call with the list of gaps fixes most
  answers; what is left is shown to the person.
- **D3 The correction cannot change the result.** Same number of findings, same file, only improvements are taken. Otherwise the gym would
  measure the correction and not the rule. Only the line number may move, to the quoted line.
- **D4 Same call in gym and review.** `RuleCall` is used by both, so the cost in the gym is the cost of a review.
- **D5 No code in the rule repository.** Result files say only whether the line was found, because cases may come from real pull requests.
- **D6 Prompt version.** An older measurement does not block a release and stops no rule: the rule is the same, only its texts change. It is
  offered for measuring again, because hits may change with any prompt.
- **Not part of this change:** a second model that judges the text, and dropping findings without a real line.
