# Design: add-back-navigation

## Context

`MainViewModel` shows one `Page` and keeps no page before it. `FindingQueueViewModel.ToDoCommand` always calls `OpenToDo()`,
`RuleDetailViewModel.BackCommand` always `OpenRules()`. `OpenQueue` first navigates to "Last run" and then replaces the page, so the side bar
marks "Last run" whatever the origin, and a page is built and read that nobody sees. `Navigate` builds To do, Open pull requests and Last run
anew each time, so filter and selection would be lost on the way back.

## Decisions

- **D1 One history in the window, no link per page.** `MainViewModel` keeps a stack of the pages shown: page object, page key, area, label. A
  page never names its own origin, so a new way to a page needs no code for the way back.
- **D2 Every change of page counts,** by a button, a link, the search, a job, the side bar or the activity bar. So a wrong click in the side
  bar does not lose the findings either. One user action is one step: `OpenQueue`, `OpenRule`, `OpenRunReview` and `ShowRun` set area, key and
  page together and do not show a page in between. Showing the same top-level page again (refresh, model access changed) and changing the section
  within Settings add no step.
- **D3 Back only goes back.** The page left by Back is dropped; there is no Forward. At most 20 steps, the oldest is dropped. The history is
  not kept over a restart.
- **D4 The page object comes back, not a new one.** That keeps filter, tab, chosen finding and draft comments without storing them a second
  time. On return To do, Open pull requests, Last run, Rules and the rule detail read their data again with the `Reload` they have:
  - Open pull requests: `Reload` builds the rows anew, so it keeps the ticked ids; the row that was opened is selected and scrolled into view.
    Coming back does not start the automatic sync again (`_synced` stays).
  - Last run: keeps "Full matrix" and the chosen category tab.
  - Findings: stay as they were. Only when a pull request of the queue was reviewed again meanwhile are they read again; the chosen finding and
    its draft are kept when the finding still exists.
- **D5 Place and text.** `MainWindow` draws the link above the page, at the place of the old links, style `Link`: "← " and the label of the page
  it leads to. Labels: the name of the entry ("Open pull requests", "Rules"), for pages below a page "Findings of #42" (several pull requests:
  "Findings"), the rule id, "Run review". Without a page before it nothing is shown and no space is kept. AutomationId `Back`, tooltip
  "Back (Alt+←)".
- **D6 Keys.** Alt+← and the back button of the mouse (XButton1) on the window. Not Backspace and not Esc: both have a meaning in the comment
  field.
- **D7 What ends the history.** Another project and the end of the setup assistant clear it: the pages before belong to another state, and the
  session of the old project is closed. A page that is no longer available ("New rules" without model access) is skipped.
- **D8 Mark in the side bar.** Findings opened from "Open pull requests" keep that entry marked, from everywhere else "Last run" as today.
  Back restores area, side bar and mark of the page it returns to.
- **D9 Design rule with a check in every pull request.** `docs/design/ui-guideline.md` gets the rule "Back leads to the page before; no page names a fixed way
  back". Three tests in `Build and test (Windows)` keep it:
  1. *No fixed way back* (`DesignGuidelineTests`): no view has a button, link or text that starts with "←" or says "Back" or "Back to …". Allowed is the
     link in `MainWindow.xaml` and what stands in the guideline with its reason: "Back" between the steps of the setup assistant, "Back to gym" (starts a
     measurement, does not go back). An exception that no view uses any more fails.
  2. *One door* (`ArchitectureTests`): `MainViewModel.Page` is set in one method only, the one that writes the history. So nobody can show a page past it.
  3. *It works from everywhere* (`BackNavigationTests`): for every entry of `NavigationMap` as origin and every page below a page (findings, rule, run review,
     measurement) the test opens it and goes back, and expects the same page object, entry and label. The origins come from `NavigationMap`, the pages
     from the page templates of `MainWindow.xaml`: a new page is tested without anyone thinking of it, and one the test cannot open fails.

## Not done

- Only renaming the link or passing an origin to the findings page: solves one of five ways and has to be repeated for each new page.
- A path like "Review › Open pull requests › #42": shows where a page belongs, not where one came from – the same fault again.
- A second Back in the header: two places for one thing.
- YAAR Web: the browser has Back.

## Risks

- Old page objects stay in memory: limited to 20 and cleared with the project.
- A page in the history may finish loading while it is not shown. It only changes itself; `Page` is set by the window alone.
