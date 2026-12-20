# Design: add-report-fixed-before-merge

## D1 History next to the latest review
`ReviewStore.Save` writes the latest review as before (`<key>-pr<id>.json`) and a copy named after the source commit into
`reviews/history/<key>-pr<id>/<commit>.json`. A second review of the same commit replaces its copy. Every reader of the
latest review stays unchanged, and listing the saved reviews still reads only the top folder. More than 20 copies: the
oldest by write time are deleted. `ReviewStore.History` returns one review per commit, oldest first; the latest file wins
over a copy of the same commit and counts even when it was saved before the history existed.

## D2 Counting
Per completed, reviewed pull request of the report: the earlier reviews are the history entries with another source commit
than the final review. Findings of the released rules in them are collected; two findings of the same rule in the same file
within three lines are one (lines move between commits). A collected finding is gone when the final review has no finding
of the same rule in the same file within three lines. Pull requests without an earlier review are left out; the card names
the base. Without any base the card shows "–" and "no completed PR was reviewed at an earlier commit".

## D3 Why not the thread state
The thread state ("fixed" in Azure DevOps) covers only posted findings and needs a call per pull request. The history also
covers observe findings and skipped ones and is local. The thread state stays in rule effectiveness ("Read comment
threads").

## D4 UI
No new screen: the existing card and one more column of the table by rule (`DataGridTextColumn`, styles of the guideline).
