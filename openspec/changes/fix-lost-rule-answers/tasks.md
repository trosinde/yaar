# Tasks: fix-lost-rule-answers

- [ ] 1.1 Probe `tool_choice: none` with tool calls in the history on the models of the endpoint; add the result to `docs/spikes/model-endpoint.md`
      without host and key. The code already falls back to `auto` when the endpoint answers 400. Owner task, the endpoint is internal. Verify:
      table in the spike.
- [x] 1.2 Final request at the limit and the line "rounds left" (D1, D2). Verify: `ModelAccessTests` – 9th request has `tool_choice` `none` and its
      JSON is the result, 400 falls back to `auto`; a further tool call fails with `tool round limit reached`; the line appears from round 6 on.
- [x] 1.3 `ParseJson` accepts exactly one object in text (D3). Verify: `ModelAccessTests` – sentence before, sentence after, fence in the middle, braces
      in strings, two objects refused, array refused.
- [x] 1.4 One correction on the endpoint and in `CopilotBackend` (D4; Copilot is only built in CI, the owner sees it with 1.8). Verify: `ModelAccessTests` – text then JSON gives the result with the tokens of both;
      twice text fails after two requests; `length` fails after one.
- [x] 1.5 Error with reason, `ModelSpend` with tokens and cost (D5). Verify: `ModelAccessTests` for the messages; `ReviewerTests`, `GymMeasureTests`,
      `CodeReferenceTests`: a failed rule has its tokens and cost; the message holds no text of the answer.
- [x] 1.6 `LimitReached` up to the review, shown in manager, web client and command line (D6). Verify: `ReviewWorkflowTests` (both
      clients show the same list); a saved review without the field loads; `DesignGuidelineTests` green.
- [x] 1.7 Docs: manual (what the two errors and the mark mean), `docs/model-access.md`, `docs/gym.md`, `docs/decisions.md` (next free number: at the limit the model
      answers with what it has read; one correction; a failed call counts its cost), roadmap row. Verify: `build/check-docs.py`, `ManualTests`.
- [ ] 1.8 Owner repeats the review of a few pull requests with both errors. Verify: the rules have a result, or the message names the reason;
      compare the number of failed rules before and after.
