# Design: sharpen-rule-writing

- **D1 The hint never blocks.** A candidate keeps its kind; `BetterTool` only adds a sentence and removes the tick. The model can be
  wrong and a team may have no analyzer. Unknown answers and analyses kept from before mean "no hint".
- **D2 No new column.** The hint stands in the line below the title, which every client shows already.
- **D3 One question more, same three steps.** "Not seen" is the first half of step 2, so "Reject · go to step 3" stays valid.
- **D4 `Context` is added to, never replaced.** It may hold a table a person wrote; the model gets no chance to drop it.
  `applies_to` is replaced as a whole, visible in the diff. A text that no longer loads is restored on accept, as before.
- **D5 Unknown paths stay visible.** The model writes `<path: what it holds>` instead of inventing one; the person fills it in.
- **D6 One list, one place.** The checklist for a finished rule stands in `yaar-rule-check`; the others call it. It is a skill and no
  command: every point needs judgement, the exact part is `yaar rules validate`. It needs no model call of YAAR.
- **D7 No finding without a quote.** A check that always finds something is ignored soon.
- **D8 Red goes back to draft, locally.** A rule that cannot work should not comment on pull requests. The verdict comes from a language
  model, so it needs a quote, only red counts, and nothing is committed: the push stays with the person. An old measurement
  stays valid when only the status changed, so red also stops a release and the batch; else the rule would come straight back.
- **D9 Not measured.** Whether the prompts lead to better rules shows in the gym of a team, not in the tests (decision 127).
