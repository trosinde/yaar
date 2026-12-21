# Design: change-finding-decision-area

## D1 The page
```
← To do                                                             Run again
#42 Add order worker · Demo Author · feature
Rules in this review: 1 with findings · 1 nothing found   [Show]   [Report a missed problem …]
--------------------------------------------------------------------------------
list of findings | DEMO-003 Dispose disposable fields · major · L3   ‹ Previous  Next ›
                 | src/Shop/InvoiceExport.cs:5     [Rule in the wiki] [Open PR #42]
                 | message, fix, code
                 |
                 | Comment on your decision – Post, Wrong or Skip
                 | [ free text, full width                                       ]
                 | Kept with your decision, never posted in the pull request. Needed for
                 | Wrong: there it goes into the test case for the gym.
                 | [Post as comment (P)] [Wrong (false positive) (F)] [Skip (S)]
```
Above the line: the pull request. Below: the finding. The bar follows the pull request of the chosen finding.

## D2 One field, three decisions
| Decision | Comment | Goes to |
|---|---|---|
| Post | optional | decision |
| Skip | optional | decision |
| Wrong | needed | decision and test case in the rule repository |
| any change of someone else's decision | needed | decision, as today |

- The name of the field names all three decisions, so nobody looks for another one. While the decision of someone else is changed,
  "(needed to change the decision of …)" follows the name.
- Size: full width of the finding, about 5 lines high when empty (100 px), grows with the text to about 12 lines (240 px), then scrolls.
  No limit on the length of the text.
- F with an empty field: nothing is stored, the focus goes into the field, and below it stands "Say why the finding is wrong: the
  gym and the AI assistant use it to improve the rule." Ctrl+Enter in the field then stores it as wrong.
- Letters in the field are text. Esc gives the focus back to the page and keeps the text, then P, F and S work.
- The text is cleared after a decision. Choosing another finding with text in the field keeps it for its finding until the page is left.
- "Change decision (C)" shows only for a decided finding, in place of the three buttons.
- The hint stays visible: text for Wrong can be read by everyone with access to the rule repository.
- The ready-made reasons ("Correct and important", "Correct, but not worth a comment") are not replaced: Post and Skip say the
  same. Reasons already stored stay readable.

## D3 Rules in this review
`ReviewWorkflow` returns the groups (outcome, rule ids, findings per rule) next to the short line. "Show" opens a side panel as on
"Last run", so the finding does not move. Order: findings, failed, nothing found, no matching file. "Failed" comes second: such a
rule did not check anything. Outcomes without a rule are left out.

## D4 Report a missed problem
A side panel with rule, file, line (optional) and "What did the rule miss?". The rule is chosen from the rules of the review, so no id
has to be typed; the file is typed or pasted. The comment is needed, for the same reason as for Wrong. The file under
`evaluation/feedback/<rule>/` holds it like the comment of a false positive; without the name of the person.

Two ways lead there: the bar of the page, and "Report a missed problem …" on the row of a reviewed pull request in "Open pull
requests" – the way for pull requests without findings. On the command line `yaar review missed` takes `--comment`, optional, so
existing scripts go on.

## D5 The finding as it will be posted
Message and fix are already rendered the same way as the comment. The line "The rule is in observe: it posts only when you decide
so." stays. A test compares the shown message and fix with the posted comment, so they cannot drift apart unnoticed.

## D6 Line breaks
List, tooltips and "Skipped by you on …" show a comment with its lines; the log file writes it on one line, one entry per decision.

## D7 Links in both comments
- A link is an address with `http://` or `https://`, or `[text](address)` with such an address. Everything else, also other
  kinds of address such as `file:` or `javascript:`, stays plain text. No other formatting is read: a comment is text.
- The field shows what was typed. Links can be clicked wherever the stored comment is shown: note at the finding, "Test cases" in
  the rule detail, YAAR Web. They open in the browser and show the address in the tooltip. Tables and tooltips show plain text.
- One function in `Yaar.Application` finds the links for manager and YAAR Web. YAAR Web encodes the text and opens links with
  `rel="noopener noreferrer"`.
- The comment is stored as typed. The gym and the AI assistant read the text and the address but do not open it, so the hint of
  the field says "Links are for people: write the reason itself, too."
