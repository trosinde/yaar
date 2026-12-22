# Design: tidy-pull-request-list

## Context

`change-finding-decision-area` (D4) put a second way to "Report a missed problem …" on the row, because a review without findings has no
finding to open. The page of the findings took its pull request from the chosen finding, so without one its bar was empty.

## Decisions

- **D1 The page knows its review, not only its finding.** When one pull request is opened and its review found nothing, title, "Rules in
  this review", "Run again" and "Report a missed problem …" belong to that review. Several pull requests without any finding keep the empty page.
- **D2 Words stay reachable.** The state keeps its text in the view model: sorting, tooltip and screen readers use it, only the cell shows
  the drawing. A test fails when a state has no drawing.
- **D3 "Share now" stays a link with words.** It is an action with a visible trigger; the column is as wide as its content, so it is
  narrow while nothing waits.
- **D4 Own line drawings,** like the area icons: 24 px grid, stroke 1.7, no image, no new font.

## Risks

- A pull request that changed since its review opens "Run review", so a missed problem of the older review has no way from the list any
  more; it is reported after the new review, or from To do. Accepted: the list is for scanning.
