# Tasks: change-finding-decision-area

## 1. Core and command line
- [ ] 1.1 `ReviewWorkflow`: short line with numbers and groups per outcome (D3). Verify: `ReviewWorkflowTests` with all four outcomes, without failed rules, and a review without recorded rules.
- [ ] 1.2 `Missed` takes a comment and writes it into the feedback file; `yaar review missed --comment` (D4). Verify: tests of the file with and without comment, no name of a person in it; `ReviewCommand` test.

## 2. Page "Going through findings"
- [ ] 2.1 One field "Comment on your decision – Post, Wrong or Skip"; drop-down and second card removed (D2). Verify: `ReviewPagesTests`: two lines stored, F without text stores nothing, F with text stores the case, comment needed for the decision of someone else.
- [ ] 2.2 Keys: letters in the field are text, Esc leaves it, Ctrl+Enter stores as wrong (D2). Verify: manual check of P, F, S and C inside and outside the field.
- [ ] 2.3 Bar of the pull request with rules and "Report a missed problem …", both as side panels (D1, D3, D4). Verify: `ReviewPagesTests`; manual check with 40 rules at the smallest window size.
- [ ] 2.4 Fold-outs "Comment as it will appear in the pull request" and "Markdown source" removed (D5). Verify: test that shown message and fix equal those of the posted comment.
- [ ] 2.5 Line breaks in list, tooltip and note; one line in the log (D6). Verify: `ReviewPagesTests`.

## 3. Open pull requests
- [ ] 3.1 "Report a missed problem …" on reviewed pull requests, also without findings; not on pull requests without a review (D4). Verify: `ReviewPagesTests`.

## 4. YAAR Web
- [ ] 4.1 One text area per finding for all decisions, line breaks shown. Verify: `ReviewTests` in `Yaar.Web.EndToEnd` with a comment of two lines.
- [ ] 4.2 Missed problem with comment, also for a review without findings. Verify: `ReviewTests` in `Yaar.Web.EndToEnd`.

## 5. Links
- [ ] 5.1 Function that finds the links of a comment (D7). Verify: tests with a bare address, `[text](address)`, an address before a full stop, `file:` and `javascript:`.
- [ ] 5.2 Links shown at the finding and in the rule detail, for both comments. Verify: `ReviewPagesTests`, `TrainPagesTests`; manual check that a click opens the browser.
- [ ] 5.3 Links in YAAR Web. Verify: `ReviewTests` in `Yaar.Web.EndToEnd` with a link and with a script in the comment.

## 6. Look and docs
- [ ] 6.1 UI guideline: only existing tokens and components. Verify: `DesignGuidelineTests`.
- [ ] 6.2 Manual chapters 7, 8, 13 and 16, among them "Why a finding is wrong". Verify: `build/check-docs.py`, `ManualTests`; screenshots come from the workflow after the merge.
