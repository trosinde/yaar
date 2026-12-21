# Tasks: change-finding-decision-area

## 1. Rules in this review
- [ ] 1.1 `ReviewWorkflow`: short line with numbers and groups per outcome (D2). Verify: `ReviewWorkflowTests` with all four outcomes, without failed rules, and a review without recorded rules.
- [ ] 1.2 `FindingQueueView`: closed line below the title, groups when opened, gone from the card (D1). Verify: `ReviewPagesTests` (line, groups, stays open on the next finding); manual check with 40 rules at the smallest window size.

## 2. Your decision
- [ ] 2.1 Card with text field and ready-made reasons instead of the drop-down (D3). Verify: `ReviewPagesTests`: two lines stored, ready-made reason added to typed text, reason needed for the decision of someone else.
- [ ] 2.2 Esc leaves the field, letters in the field are text (D3). Verify: manual check of P, F, S and C inside and outside the field.
- [ ] 2.3 Text goes along to "Wrong" and back on Cancel (D4). Verify: `ReviewPagesTests`.
- [ ] 2.4 Line breaks in list, tooltip and note; one line in the log (D5). Verify: `ReviewPagesTests`.

## 3. YAAR Web
- [ ] 3.1 Text areas for the reason, line breaks shown (new decision and "Change decision"). Verify: `ReviewTests` in `Yaar.Web.EndToEnd` with a reason of two lines.

## 4. Look and docs
- [ ] 4.1 UI guideline: only existing tokens and components. Verify: `DesignGuidelineTests`.
- [ ] 4.2 Manual chapters 8 (going through findings) and 16 (YAAR Web). Verify: `build/check-docs.py`, `ManualTests`; screenshots come from the workflow after the merge.
