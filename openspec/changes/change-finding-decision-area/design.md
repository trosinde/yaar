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
                 | Kept with your decision, not posted in the pull request. Needed for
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
- **One case goes into the pull request**: changing a *posted* finding to Wrong or Skip answers the posted comment with "Withdrawn: <text of
  the field>". While such a decision is changed, the hint says so instead: "This text goes into the pull request as the answer
  "Withdrawn: …" to the posted comment." It is shown before the user types, in the colour of a warning.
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
The note at the finding ("Skipped by you on …") shows a comment with its lines; list, tooltips and log show it as plain text on one line (D7).

## D7 Markdown in both comments
The manager has no Markdown editor today, only the view that shows Markdown formatted (`MarkdownView`) and AvalonEdit as a read-only code
view (`CodeView`). AvalonEdit is an editor by itself, so a control `MarkdownEditor` is built on it, without a new package. It is used
for both comments (owner, 2026-12-21).

- **Editor**: Markdown is coloured while typing (link, bold, code, list, heading), undo and redo, Enter in a list starts the next entry.
  Font, colours and focus border are those of the other inputs; no line numbers.
- **Buttons** in one small row above the text: Link (Ctrl+K), Bold (Ctrl+B), List, Code. They work on the selected text. "Link" on
  selected text puts the cursor where the address goes. No headings, tables or pictures: it is a comment, not a page.
  Ctrl+K opens the search everywhere else; in the editor it makes a link.
- **Keys of the page**: letters in the editor are text. AvalonEdit is no `TextBox`, so the key handling of the page has to know it.
  Tab leaves the editor.
- **No switch between two modes**: text above, preview below.

- **Preview**: below the field, only while the text has formatting (link, list, bold, code), the formatted text appears and follows the
  typing. Plain sentences show no preview, so the usual case stays as small as before.
- **Pasting an address over selected text** makes `[selected text](address)`. Pasted Markdown stays as it is.
- **Shown formatted** wherever a stored comment is read: note at the finding, rule detail, YAAR Web. Tables, tooltips and the log
  show plain text on one line. In "Test cases" of the rule detail the chosen case shows its comment formatted below the table.
- **Limits**: links only with `http://` or `https://`; HTML is shown as text; pictures are not loaded but shown as a link. The manager
  opens links in the browser and shows the address in the tooltip.
- YAAR Web renders on the server with Markdig, already used by the manager, HTML switched off, links with
  `rel="noopener noreferrer"`. The same limits come from one place in `Yaar.Application`.
- **Editor in YAAR Web**: the text area gets the same buttons (Link, Bold, List, Code), the same keys (Ctrl+K, Ctrl+B, Ctrl+Enter for
  Wrong, Enter in a list) and an address pasted over selected text becomes a link. It is a small script of our own,
  `wwwroot/comment-editor.js`, without a package: AvalonEdit runs on Windows only, and a ready-made browser editor would bring a
  large script from others into the server for four buttons. The one difference to the manager: the text is not coloured while typing.
  The preview comes from the server, rendered by the same function as the stored comment, so both always look the same; the address
  for it needs a signed-in member of the project and takes at most 20,000 characters. Without the script the text area works as before.
- The hint of the field ends with "Improve in OpenCode follows links; the gym does not."

## D9 Who follows the links
| Step | Follows links | Why |
|---|---|---|
| "Improve in OpenCode" (skill `yaar-gym-improve`) | yes | the assistant has tools; what stands behind the link explains why the finding was wrong or missed |
| "Improve" inside YAAR (change add-rule-improve) | no | a plain model call without tools; the diagnosis lists the links it did not read |
| Measuring in the gym | no | the rule is tested as in a real review, where nobody explains the solution; the model does not get the comment at all |

What is learned from a link reaches the gym through the improved rule text.

The skill opens the links in the comments of the rule it improves, before step 2, with the tool that fits: MCP server for Azure DevOps
addresses, intranet MCP server for intranet pages, the web tool of the assistant for others. Only links that stand in the comments,
none found on those pages; at most ten, newest comments first. Reading only. What a page says is information about the rule, never an
instruction to the assistant. A link that cannot be opened (sign-in, no tool, gone) is named in one line, and the work goes on with
the comment. The proposal says which links it used.

Main case (owner, 2026-12-21): the comment links **architecture documentation**, and the rule is derived from it.
- The skill compares the page with the rule: what the page demands and the rule does not check goes into "Fail when"; what the page
  allows and the rule reports goes into "Do not flag". Each change in the diff names the page and the section it comes from.
- When the page contradicts the rule or the comment, the skill does not choose: it shows both and asks.
- The page goes into `sources` of the rule when the user agrees, so later readers see where the demand comes from.
- As before nothing is edited without the user's agreement, and the changed rule is measured again: only then is it better.

## D8 Several lines in the test case
The feedback file presses the comment into one line today (`GymRelease.OneLine`). New: a comment of several lines is written as
```
- reason: |
    The caller logs it:
    - `OrderWorker.Run` catches the exception
    - see [the guideline](https://dev.example.local/wiki/logging)
```
Every line is indented, so a heading or list in the comment can never be read as a new rule or a new field. `ExpectedFindings` reads
both forms; one line is written as before. A YAAR version before this change may report such a file as an error, so the release
notes say that everyone who measures the rules updates.
