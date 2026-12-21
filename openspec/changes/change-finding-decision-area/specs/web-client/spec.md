## ADDED Requirements

### Requirement: One comment per finding in the browser
The findings page of YAAR Web SHALL offer one text area of several lines per finding, named "Comment on your decision – Post, Wrong or Skip", for "Post", "Wrong (false positive)" and
"Skip", needed only for wrong and for changing the decision of someone else, and SHALL show a stored comment with its line breaks.

#### Scenario: Comment with two lines
- **WHEN** a member writes two lines and clicks "Wrong (false positive)"
- **THEN** the finding shows "wrong by <user>" with both lines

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
