# Design: change-overview-by-category

Visual design of the page: variant B of https://claude.ai/artifact/SVnneM9tF5DUC4hnBfsPdL, one section per category.

## D1 Narrow table instead of blocks
Chats break or cut wide Markdown tables. Up to 8 rules with a hit stay a matrix; above that the table names rules:

| | PR | Title | Author | Findings | Rules (API-…) |
|---|---|---|---|---|---|
| 🟡 | #42 | Add order worker | Demo Author | 🟡 12 · ⚪ 24 | 🟡 001 ×3, 004 ×3, 007 ×3, 018 ×2, +1 more · ⚪ 10 rules |

At most four rules per severity are named, most findings first. Minor rules are only counted unless the pull request
has nothing worse. The prefix all ids of the category share goes into the column title. Hits per rule are one line
below the table.

## D2 Page
Built from the same data as the tables, in the core, so every client gets it. One file without external resources and
with a content security policy that allows none; every text of a review is HTML-encoded, only http(s) addresses become
links. Pull requests link to `<repository>/pullrequest/<id>`. Nothing is hidden for good: minor findings can be
switched off, the full matrix on.

## D3 Place and link
Next to the saved reviews, not in the rule or code repository, so it cannot be committed by accident. The link is a
`file:///` address. Whether an assistant opens such a link is up to it; `--open` is the way that does not depend on it.
`--open` without `--pr` does not make a new overview, because that would lose the `new` marks.

## D4 Cost per category
With several categories the column USD adds up the calls of the category's rules (`Runs`); reviews saved without them
show `?`.
