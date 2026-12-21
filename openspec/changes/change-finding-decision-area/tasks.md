# Tasks: change-finding-decision-area

## 1. Core and command line
- [ ] 1.1 `ReviewWorkflow`: short line with numbers and groups per outcome (D3). Verify: `ReviewWorkflowTests` with all four outcomes, without failed rules, and a review without recorded rules.
- [ ] 1.2 `Missed` takes a comment and writes it into the feedback file; `yaar review missed --comment` (D4). Verify: tests of the file with and without comment, no name of a person in it; `ReviewCommand` test.

## 2. Page "Going through findings"
- [ ] 2.1 One field "Comment on your decision – Post, Wrong or Skip"; drop-down and second card removed (D2). Verify: `ReviewPagesTests`: two lines stored, F without text stores nothing, F with text stores the case, comment needed for the decision of someone else.
- [ ] 2.2 Keys: letters in the field are text, Esc leaves it, Ctrl+Enter stores as wrong (D2). Verify: manual check of P, F, S and C inside and outside the field.
- [ ] 2.3 Bar of the pull request with rules and "Report a missed problem …", both as side panels (D1, D3, D4). Verify: `ReviewPagesTests`; manual check with 40 rules at the smallest window size.
- [ ] 2.4 Fold-outs "Comment as it will appear in the pull request" and "Markdown source" removed (D5). Verify: test that shown message and fix equal those of the posted comment.
- [ ] 2.5 Note with its lines; one line in list, tooltip and log (D6). Verify: `ReviewPagesTests`.

## 3. Open pull requests
- [ ] 3.1 "Report a missed problem …" on reviewed pull requests, also without findings; not on pull requests without a review (D4). Verify: `ReviewPagesTests`.

## 4. YAAR Web
- [ ] 4.1 One text area per finding for all decisions, line breaks shown. Verify: `ReviewTests` in `Yaar.Web.EndToEnd` with a comment of two lines.
- [ ] 4.2 Missed problem with comment, also for a review without findings. Verify: `ReviewTests` in `Yaar.Web.EndToEnd`.

- [ ] 4.3 Hint for a posted comment that is withdrawn, in the manager and in YAAR Web (D2). Verify: `ReviewPagesTests`, `ReviewTests` in `Yaar.Web.EndToEnd`.
- [ ] 4.4 Editor in the browser: `comment-editor.js` with buttons, keys and preview from the server (D7). Verify: `Yaar.Web.EndToEnd`: each button with and without a selection, pasted address, preview equals the stored comment, preview refused without a session, text area usable with JavaScript off; `WebDesignTests`.

## 5. Markdown in both comments
- [ ] 5.1 Test case with a comment of several lines, written and read (D8). Verify: gym tests: list, code block, "## DEMO-002" and "- reason:" inside a comment, one line as before, existing files under `demo/`.
- [ ] 5.2 Limits in one place: links `http`/`https` only, HTML as text, no pictures (D7). Verify: tests with `file:`, `javascript:`, HTML and a picture.
- [ ] 5.3 Control `MarkdownEditor` on AvalonEdit for both comments: colours, buttons, keys, Esc and Tab leave it (D7). What the buttons do to the text lies in `Yaar.Manager.Core`. Verify: tests of the text functions (link, bold, list, code, with and without a selection); `DesignGuidelineTests`; new control listed in section 7 of `docs/design/ui-guideline.md`; manual check of P, F, S, C, Ctrl+K and a screen reader name.
- [ ] 5.3a Preview below the field, address pasted over a selection (D7). Verify: `ReviewPagesTests` for when the preview shows; manual check of pasting.
- [ ] 5.4 Stored comments formatted at the finding and in the rule detail. Verify: `ReviewPagesTests`, `TrainPagesTests`; manual check that a link opens the browser.
- [ ] 5.5 YAAR Web shows them formatted. Verify: `ReviewTests` in `Yaar.Web.EndToEnd` with a link, a list and a script.
- [ ] 5.6 Prompt of the AI assistant and `yaar-gym-improve` get the comment with its lines. Verify: test of the text handed over.

- [ ] 5.7 Skill `yaar-gym-improve` reads the links of the comments (D9). Verify: skill check in CI; manual run in OpenCode with an Azure DevOps link, an intranet link and a dead one.
- [ ] 5.8 Skill `yaar-gym-improve` derives changes from linked architecture documentation, with page and section, `sources` and the question on a contradiction (D9). Verify: manual run in OpenCode over synthetic documentation under `demo/` for the three scenarios.
- [ ] 5.9 A test makes sure that the prompt of a gym measurement never holds the comment of a case (D9). Verify: that test.

## 6. Look and docs
- [ ] 6.1 UI guideline: only existing tokens and components. Verify: `DesignGuidelineTests`.
- [ ] 6.2 Manual chapters 7, 8, 13 and 16, among them "Why a finding is wrong". Verify: `build/check-docs.py`, `ManualTests`; screenshots come from the workflow after the merge.
