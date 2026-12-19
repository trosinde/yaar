# Design: change-navigation-areas

## D1 Areas
`Area` is To do, Review, Train, Reporting, Settings. `NavigationMap.Areas` is the one list of them: label, tooltip, block (a line parts
the blocks) and `Visible`. The activity bar and the blocks of To do ask it, so a later change for access rights has one place. Hiding an
area is no protection: who may change rules is set in the rule repository in Azure DevOps.

## D2 Last page
`LastWorkPage` keeps its name in `manager.json` and is the last page of To do, Review or Train, where the manager starts. Review and
Train have their own last page; without one, `LastWorkPage` counts when it belongs to the area, so an older file keeps its meaning.

## D3 Numbers
The pages hand what they read to `WaitingCounts`: To do, Open pull requests, Rules, Gym, the end of a review run and of an automatic run,
and every decision on a finding. Nothing is polled. Only when the manager starts on another page than To do, or the project changes
there, is one read made in the background. The numbers are therefore as of the last read; what is unknown shows no number. The rule
which pull request and which rule waits is in the application layer (`PullRequestRow.Waits`, `RuleRow.Waits`) and the same for page and
number. "New rules" has no number: counting needs a scan of Azure DevOps.

## D4 Icons
The design canvas draws the area icons as lines; Segoe Fluent Icons has no dumbbell. They are `Path` data on a 24 px grid in the colour
of the button, no image files.

## D5 Narrow window
At 960 px the search gives way first (its text is trimmed), then nothing else has to: project 180 px, jobs at least 130 px.
