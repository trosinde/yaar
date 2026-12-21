## MODIFIED Requirements

### Requirement: Going through findings
The queue SHALL show the undecided findings one at a time, most severe first, with pull request, rule, status, file and
line, message and fix as they will be posted, and the code around the line. The finding SHALL have no drop-down and no
fold-out. "Post" (P), "Wrong" (F) and "Skip" (S) SHALL decide and go to the next finding; "Back" (K) SHALL return to the
previous one.

#### Scenario: Post
- **WHEN** the user presses P on a finding of an unchanged pull request
- **THEN** the comment is posted under the user's account, the decision is stored and the next finding is shown

#### Scenario: Wrong
- **WHEN** the user has written a comment and presses F outside the field
- **THEN** the finding becomes a good test case of its rule, the decision is stored and "Measure <rule> again now" is
  offered

### Requirement: Comment on a false positive
"Wrong (false positive)" SHALL need the text of the comment field and SHALL store it with the finding as a good case in the rule
repository. The manager SHALL bring it to the rule branch in the background and SHALL say how that ended. The name of the person
SHALL NOT be stored.

#### Scenario: Wrong with a comment
- **WHEN** the user writes "The caller logs it." and clicks "Wrong (false positive)"
- **THEN** `evaluation/feedback/<rule>/` has a file with the finding and the comment, and the next finding is shown at once

#### Scenario: No comment
- **WHEN** the field is empty and the user presses F
- **THEN** nothing is stored, the focus is in the field and the page says "Say why the finding is wrong: the gym and the AI
  assistant use it to improve the rule."

#### Scenario: Not published
- **WHEN** the rule folder has no remote or the push is refused
- **THEN** the page says why; the file stays in the rule folder and goes with the next one

### Requirement: Missed problem
"Report a missed problem …" SHALL belong to the pull request, not to a finding. It SHALL ask for a rule of the review, a file, an
optional line and what the rule missed, and SHALL add a bad test case with that comment (as `yaar review missed`). It SHALL be
offered on the page of the findings and for every reviewed pull request in "Open pull requests", also without findings.

#### Scenario: Missed problem
- **WHEN** the user reports DEMO-001 at OrderWorker.cs line 11 of pull request 42 with "The exception is swallowed."
- **THEN** a bad case "bad: missed in pull request 42 …" with the comment is added to the rule

#### Scenario: Pull request without findings
- **WHEN** the review of pull request 43 found nothing and the user chooses "Report a missed problem …" on its row
- **THEN** the same form opens for pull request 43

#### Scenario: No comment
- **WHEN** the field "What did the rule miss?" is empty
- **THEN** "Add bad case" is disabled

### Requirement: Rules in this review
The finding queue SHALL show for the pull request of the chosen finding what the rules of the review did, outside the
finding, as one line below the title of the pull request with the number of rules per outcome. "Show" SHALL list the rules in
groups: with findings, failed, nothing found, no matching file. Outcomes without a rule SHALL be left out.

#### Scenario: Three rules
- **WHEN** a review of pull request 42 ran DEMO-001 with 2 findings, DEMO-003 without a finding and DEMO-004 without a matching file
- **THEN** the page shows "Rules in this review: 1 with findings · 1 nothing found · 1 no matching file" below the title, and
  the finding shows nothing about the other rules

#### Scenario: Opened
- **WHEN** the user clicks "Show"
- **THEN** DEMO-001 stands under "With findings" with "2 findings", DEMO-003 under "Nothing found" and DEMO-004 under "No matching file"

#### Scenario: Older review
- **WHEN** the review was saved before the rules of a review were recorded
- **THEN** the line is not shown

## ADDED Requirements

### Requirement: One comment field for every decision
The finding queue SHALL have one free text field of several lines over the full width, always shown, for Post, Wrong and Skip.
It SHALL be named "Comment on your decision – Post, Wrong or Skip". It SHALL be optional for Post and Skip. The page SHALL say that the text is not posted in the pull request, and
that for Wrong it goes into the test case.

#### Scenario: Long comment
- **WHEN** the user writes more lines than the empty field shows
- **THEN** the field grows with the text up to about 12 lines and scrolls after that

#### Scenario: Name of the field
- **WHEN** a finding is shown
- **THEN** "Comment on your decision – Post, Wrong or Skip" stands above the field, and the three buttons directly below it

#### Scenario: Skip with two lines
- **WHEN** the user types two lines and clicks "Skip"
- **THEN** the decision is stored with both lines, and nothing is posted

#### Scenario: Posted comment is withdrawn
- **WHEN** the user presses "Change decision" on a posted finding
- **THEN** the page says "This text goes into the pull request as the answer "Withdrawn: …" to the posted comment." instead

#### Scenario: Keys
- **WHEN** the user types "p" in the field, then presses Esc and P
- **THEN** the first p is text, and the finding is posted only by the second one

### Requirement: Markdown editor for comments
The comment on a decision and the comment on a missed problem SHALL be written in a Markdown editor that colours Markdown while
typing and has the buttons "Link", "Bold", "List" and "Code", which work on the selected text. While the text has formatting, a
formatted preview SHALL stand below the editor.

#### Scenario: Link button
- **WHEN** the user selects "guideline" and clicks "Link"
- **THEN** the editor holds "[guideline]()" with the cursor between the round brackets

#### Scenario: Letters are text
- **WHEN** the user types "post" in the editor
- **THEN** nothing is posted or decided

#### Scenario: Preview
- **WHEN** the user types a list into the field
- **THEN** the formatted list stands below the field; with plain sentences there is no preview

#### Scenario: Address pasted over a word
- **WHEN** the user selects "guideline" in the field and pastes "https://dev.example.local/wiki/logging"
- **THEN** the field holds "[guideline](https://dev.example.local/wiki/logging)"

### Requirement: Stored comments shown formatted
The manager SHALL show the stored comments formatted at the finding and in the rule detail. Only `http://` and `https://` addresses
SHALL be links; HTML SHALL be shown as text and pictures SHALL NOT be loaded.

#### Scenario: Link in the comment on a decision
- **WHEN** a finding was marked wrong with "See [the guideline](https://dev.example.local/wiki/logging)."
- **THEN** its note shows "the guideline" as a link, and a click opens that address in the browser

#### Scenario: Other address
- **WHEN** a comment holds "[here](file:///c:/tools/run.exe)"
- **THEN** it opens nothing

### Requirement: Lines of a comment in the test case
The test case of a wrong finding or a missed problem SHALL hold the comment with its lines. No text in a comment SHALL be read as
another rule, case or field. Test cases with a comment of one line SHALL stay readable as before.

#### Scenario: List in a comment
- **WHEN** a finding is marked wrong with a sentence and a list of two entries
- **THEN** the test case read again holds the same three lines

#### Scenario: Heading in a comment
- **WHEN** the comment has a line "## DEMO-002"
- **THEN** the test case still belongs to DEMO-001 only
