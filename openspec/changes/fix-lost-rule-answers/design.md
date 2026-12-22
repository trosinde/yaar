# Design: fix-lost-rule-answers

## D1 Final answer at the limit
After round 8 (`DefaultMaxToolRounds`) the results of the tool calls are sent back as today, followed by a user message: "No more files can be
read. Answer now with the JSON object, based on what you have read. Report only what you can prove from it." This request keeps `tools`, because
the history contains tool calls, and sets `tool_choice: none`. If the model asks for a tool again, the call fails with
`tool round limit reached`. This replaces today's ninth request, so the number of requests at the limit stays the same.

Whether every model of the endpoint honours `tool_choice: none` was not probed in the spike (task 1.1). When the endpoint answers 400 to it, the same
request is sent once with `auto`.

## D2 The limit stays at 8
Every round sends everything read so far again, so a higher limit makes exactly the most expensive calls more expensive. From round 6 on, the
last tool result of a round ends with a line `[YAAR: <n> rounds left. Ask for several files in one round.]`. It is added by the gateway, not by the
tool, so `ReadFileTool.Content` and the check of quotes are not affected. Prompts do not change, so neither does `PromptVersion`.
The mark of D6 shows how often the limit is still reached; a higher limit is decided on those numbers.

## D3 Which object counts
`ParseJson` tries in this order: the whole text, the content of a code fence anywhere in the text, the JSON objects at the top level of the text. It takes the
result only when there is exactly one object. With none, several or a broken one it does not guess. Objects are found with `Utf8JsonReader`, not with a
regular expression, so braces in strings do not count.

## D4 One correction
Without a usable object the answer goes back into the conversation with "Your answer was not a single JSON object. Send only the JSON object, no
other text.", `tool_choice: none`. Once per `RunAsync`. An empty answer is not put into the history (some endpoints refuse an empty
assistant message). No correction when `finish_reason` is `length` or `content_filter`: it would end the same way.
GitHub Copilot: the same second question in the same session. The endpoint's wrong answer is still never asked through Copilot (decision 38).

This is not the correction of `RuleCall` (decision 80), which completes findings that lack a reference to the code; both may happen.

## D5 Errors carry what they cost
New `ModelSpend` (input and output tokens, cost), noted on the exception itself (`Exception.Data`) by an exception filter. So it works for every
type – wrong answer, limit, endpoint error, time-out – and no `catch` block changes. Nothing used means nothing noted.
Messages, after `model <id> did not return a JSON object`:
The finish reason is left out when the endpoint sends none.
- `(empty answer, finish reason stop)`
- `(812 characters of text, finish reason stop)`
- `(cut off at 16000 output tokens)` for `length`

The text itself is not in the message: it may quote code, and errors are shown, exported and shared.
`Reviewer` and `GymMeasure` record tokens and cost of the exception. `RuleCall` adds the cost of a failed correction to the first answer.
An unavailable endpoint after some successful rounds carries the tokens of those rounds too; when GitHub Copilot answers instead, they are added to
its answer.

## D6 Mark at the limit
`GatewayResult`, `RuleAnswer` and `RuleRun` get `LimitReached` (optional in saved files, missing = false). The rule keeps its outcome; the list of
rules in a review and `yaar review run` add "reading limit reached". It is not an error: findings are valid, but "nothing found" may be incomplete.
