# Proposal: change-navigation-areas

## Why

Owner decision (19.12.2026): the activity bar only knows "Work" and "Reporting", while the two things people do – review and train –
hide in the side bar. As areas of their own they are one click away, show how much waits, and can later be given to people separately
(access rights). The side bar then only needs the pages of the chosen area.

## What Changes

- **Activity bar**: To do, Review, Train, Reporting and, at the bottom, Settings; each an icon with its name below and the number of
  things waiting. "Work" is gone.
- **Side bar**: only the pages of the chosen area below its name, with numbers (open pull requests, rules, running measurements). To do
  is a single page and has none.
- **Header** on every page: project, search, jobs. The branches of the project move to the status bar, a wrong rule branch to a line
  below the header.
- **To do**: one block for Review and one for Train, each with a link to its area; "Go through n findings" is the one primary button.
- Each area remembers its last page; the manager starts on the last page of To do, Review or Train.
- Areas and blocks come from one list with a mark "visible". Roles are not part of this change.

## Impact

- Capabilities `ui-design`, `manager-shell`, `manager-review` (deltas). Manager core and views. Decision 79, which changes decisions 49
  and 70. Guideline sections 2, 4 and 7; manual chapters 03, 04, 05, 06, 08 and 10.
- Boards: "Train", "Review" and "To do" of the design canvas "YADE Navigation".
- `manager.json` gets `LastReviewPage` and `LastTrainPage`; a file without them keeps working. No change to the command line.
