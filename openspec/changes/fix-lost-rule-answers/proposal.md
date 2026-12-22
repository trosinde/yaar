# Proposal: fix-lost-rule-answers

## Why
Owner test 2026-12-22: in a run over the open pull requests many rules end with `tool round limit reached` or
`model … did not return a JSON object`. Such a rule has checked nothing, although the model was asked and paid for.

Causes found in the code:
- **Round limit:** `ModelGateway.RunEndpointAsync` allows 8 rounds of tool calls. When the model asks for a file once more, the call is
  thrown away. The model is never told that there is a limit and is never asked for an answer with what it has read.
- **No JSON object:** `ModelGateway.ParseJson` accepts only a bare object or an answer that starts with a code fence. One sentence before the
  object makes the answer unusable. There is no second question. `response_format: json_object` is already sent; the spike showed that it
  does not guarantee the form.
- **The message hides the reason:** `finish_reason` is not read. An empty answer, an answer cut off at 16,000 output tokens and plain text
  all give the same message, so the owner's run does not show which of them happened.
- **The cost is lost:** a failed rule is recorded with 0 tokens and no cost, in review and gym, although up to 9 requests were sent. This
  contradicts the owner decision that every model call counts.

## What Changes
- After the last tool round the model gets one final request without tools: answer now with what you have read.
- An answer with exactly one JSON object in surrounding text is accepted.
- Any other answer without a JSON object is sent back once with the request for the object only.
- The error says what came back: empty, cut off, or text, with its length and finish reason; never the text itself.
- A failed call keeps its tokens and cost, in review, gym and cost report.
- A rule that had to answer at the limit is marked in the review, because it may not have read everything it wanted.

## Impact
- Capabilities `model-access`, `local-review`.
- Code: `Yaar.Core` (`ModelGateway`, `RuleCall`, `Reviewer`, `RuleRun`, `GymMeasure`, new `ModelSpend`), `Yaar.Copilot` (`CopilotBackend`), the display of the
  rules of a review in manager, web client and command line.
- Prompt and `PromptVersion` stay; existing measurements are not offered again.
- At most one more request per model call, only where today the whole call is lost.
- Not part: a higher round limit (design D2) and repeating only the failed rules of a saved review.
