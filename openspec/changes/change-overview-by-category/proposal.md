# Proposal: change-overview-by-category

## Why
The owner's first run over 31 open pull requests with 19 rules of one category did not show the agreed matrix: the
assistant wrote its own script and its own table. And the agreed matrix does not fit this size either: 19 rules with a
hit break into three tables of 23 rows. The owner wants one table per rule category that still works as Markdown in
the chat, and below it a link to the same overview in the agreed design.

## What Changes
- `yade review overview` prints **one table per rule category**.
- A category with more than 8 rules with a hit gets a **narrow table** of six columns: severity light, pull request,
  title, author, findings, and the critical and major rules by name (minor rules are counted). No block of columns
  breaks any more; `--all` still prints the full matrix in blocks of 8.
- Rows with the same severity are sorted by the number of findings of that severity.
- The same overview as **one HTML page** next to the saved reviews (`<repository>-overview.html`), linked below the
  tables: every rule a column, findings on click, switches for minor findings and the full matrix. `--open` opens it
  in the browser; without `--pr` it opens the page of the last overview.
- Errors of pull requests with findings are listed below the tables too.
- Skill `yade-review-batch`: never an own script, output file or table; the output of `overview` is the answer.
- Decision 47.

## Capabilities

### New Capabilities
None.

### Modified Capabilities
- `review-batch`: result per category, narrow table, HTML page.

## Impact
`src/Yade.Core/Review/ReviewOverview.cs`, new `ReviewOverviewPage.cs`, `ReviewService.Overview`, `ReviewCommand`,
usage, tests, `skills/yade-review-batch/SKILL.md`, README, `docs/review.md`, manual chapters 8 and 11.
