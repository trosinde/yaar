# Proposal: tidy-pull-request-list

## Why

The list "Open pull requests" has eleven columns. Two of them repeat the same words on nearly every row: "Report …" in "Missed" and
"only here" in "Shared". They take the room that titles, authors and states need, which are cut off. The icon of Settings has rays
instead of teeth and reads as a sun or as brightness. Owner feedback of 2026-12-22 with photos of the manager.

## What Changes

- The column "Missed" and its side panel leave the list. "Report a missed problem …" stays in the bar of the pull request.
- That button also works for a review that found nothing. Until now it was disabled there, and the list was the only way.
- "Shared" shows an icon: cloud (shared), cloud with an arrow (waiting), person (from a colleague), laptop (only here). The words are
  the tooltip and the automation name. "Share now" stays a visible link next to a waiting review.
- Settings in the activity bar gets a gear with teeth.

## Impact

- Specs: `manager-review`, `manager-shell`, `review-results-sync`.
- Code: `PullRequestsPageView.xaml`, `MainWindow.xaml`, `ReviewPages.cs`. YAAR Web has neither column nor this icon.
