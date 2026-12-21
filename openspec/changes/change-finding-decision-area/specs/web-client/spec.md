## ADDED Requirements

### Requirement: One comment per finding in the browser
The findings page of YAAR Web SHALL offer one text area of several lines per finding, named "Comment on your decision – Post, Wrong or Skip", for "Post", "Wrong (false positive)" and
"Skip", needed only for wrong and for changing the decision of someone else, and SHALL show a stored comment with its line breaks.

#### Scenario: Comment with two lines
- **WHEN** a member writes two lines and clicks "Wrong (false positive)"
- **THEN** the finding shows "wrong by <user>" with both lines

### Requirement: Posted comment withdrawn in the browser
When the decision on a posted finding is changed, YAAR Web SHALL say at the text area that the text goes into the pull request as the
answer "Withdrawn: …" to the posted comment.

#### Scenario: Change of a posted finding
- **WHEN** a member opens "Change decision" on a posted finding
- **THEN** the hint stands at the text area before anything is typed

### Requirement: Markdown editor in the browser
The text areas for both comments SHALL have the buttons "Link", "Bold", "List" and "Code" and the keys of the manager's editor, and a
formatted preview while the text has formatting. The preview SHALL be rendered on the server like the stored comment, for signed-in
members of the project only. Without the script the text areas SHALL stay usable.

#### Scenario: Link button
- **WHEN** a member selects "guideline" and clicks "Link"
- **THEN** the text area holds "[guideline]()" with the cursor between the round brackets

#### Scenario: Preview equals the stored comment
- **WHEN** a member types a list with a link and then clicks "Wrong (false positive)"
- **THEN** the stored comment looks as the preview did

#### Scenario: Preview without sign-in
- **WHEN** the address of the preview is called without a session
- **THEN** it is refused

### Requirement: Comment on a missed problem in the browser
"Report a missed problem" SHALL belong to the pull request, SHALL ask what the rule missed, and SHALL be offered also for a review
without findings.

#### Scenario: Review without findings
- **WHEN** a member reports a missed problem with a comment on a review that found nothing
- **THEN** a bad case with the comment is added to the rule

### Requirement: Markdown in comments in the browser
YAAR Web SHALL show the stored comments on decisions and missed problems as formatted Markdown, with links only for `http://` and
`https://`, HTML as encoded text and no pictures loaded.

#### Scenario: Script in a comment
- **WHEN** a comment holds "[x](javascript:alert(1)) <b>y</b>"
- **THEN** the page shows no link that runs a script, and "<b>y</b>" as text
