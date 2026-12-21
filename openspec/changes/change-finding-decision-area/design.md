# Design: change-finding-decision-area

## D1 Three levels, three places
| Belongs to | Shown | Where |
|---|---|---|
| the review of the pull request | "Rules in this review" | closed `Expander` below the page title, over the full width |
| the finding | rule, place, message, fix, code, comment preview | card on the right, as today without the rules |
| the user | text and buttons | card "Your decision" below the finding |

The line follows the pull request of the chosen finding. It keeps open or closed while the user moves between findings, and
starts closed. The page height stays bound to the window; the opened groups scroll on their own (at most 200 px), so list
and finding stay usable.

## D2 Rules by outcome
`ReviewWorkflow` returns the groups (outcome, rule ids, number of findings per rule) next to the short line; the view only
shows them. Order: findings, failed, nothing found, no matching file. "Failed" comes second because it needs attention: such a
rule did not check anything. Groups without a rule are left out, in the line too.

## D3 Card "Your decision"
```
Your decision
Comment (optional) – kept with your decision, not posted in the pull request
[ free text, full width, at least 72 px, grows to 200 px, then scrolls     ]
[Correct and important] [Correct, but not worth a comment]
[Post as comment (P)] [Wrong (false positive) … (F)] [Skip (S)] [Change decision (C)]
```
- The text field is the same kind as "Why is this finding wrong?": Enter makes a new line.
- A ready-made reason fills an empty field and is added as a new line to a text; it never replaces typed text.
- P / F / S work as before while the focus is outside the field. Esc in the field gives the focus back to the page, so a
  decision by key needs no mouse; the text stays.
- When the decision of someone else is changed, the label is "Reason (needed to change the decision of …)" as today.
- "Decisions are shared with the team" is why the hint does not say "only you see it".

## D4 Text carried over to "Wrong"
"Wrong …" puts the text of the field into "Why is this finding wrong?" and the focus at its end. Cancel (Esc) puts the text, with
what was changed, back into the field. Saving clears both. Choosing another finding keeps today's behaviour.

## D5 Line breaks
A reason may now have several lines. The list, tooltips and "Skipped by you on …: …" show it with its lines; the log file writes it
on one line, so one decision stays one log entry.
