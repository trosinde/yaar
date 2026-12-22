# Change: add-back-navigation

## Why

The page with the findings of a pull request has one link at the top, "← To do", wired to that page. Whoever comes from "Open pull requests"
or "Last run" has no way back to the list and lands on a page they never opened (owner, 2026-12-22, with a photo of the screen). The rule
detail has the same fault: "← Rules", also when it was opened from To do, a report, the gym or a finding. From the gym and from "Run review"
there is no way back at all.

## What Changes

- One Back for the whole window: it leads to the page shown before, and says which one ("← Open pull requests", "← Last run", "← To do").
- It stands above the page title, where the fixed links stood, on every page that has a page before it. Alt+← and the back button of the mouse
  do the same.
- The page comes back as it was left: filter, ticked pull requests, chosen tab, chosen finding, typed comment. Its numbers are read again.
- The fixed links "← To do" and "← Rules" are gone.
- Findings opened from "Open pull requests" keep that entry marked in the side bar; today "Last run" is marked.
- A design rule in the UI guideline with a check in every pull request, so no page gets a fixed way back again.

## Impact

- Specs: manager-shell, manager-review.
- Code: `MainViewModel`, `NavigationMap`, `ReviewPages`, `RuleDetailViewModel`, `MainWindow.xaml`, `FindingQueueView.xaml`, `RuleDetailView.xaml`.
- YAAR Web: not part of it; its pages have addresses, so the back button of the browser works.
- Decision 133, roadmap 16s.
