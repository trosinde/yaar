# Tasks: add-back-navigation

- [ ] 1.1 History in `MainViewModel` (D1–D3, D7): `BackCommand`, `BackLabel`, one step per user action. Verify: new `BackNavigationTests` –
      origin Open pull requests, Last run, To do; rule from a report and from the search; finding → "Measure again" → back; two steps back; 21 steps;
      refresh adds no step; another project and the end of the setup clear it; "New rules" without model access is skipped.
- [ ] 1.2 Pages come back as they were left (D4). Verify: `BackNavigationTests` – filter "Needs decision" and two ticked pull requests, tab and full
      matrix of Last run, third finding with a draft comment; a decision made in the findings changes the number in the list after Back; a
      pull request reviewed again meanwhile shows its new findings; no second automatic sync.
- [ ] 1.3 Link in `MainWindow.xaml`, Alt+← and mouse button (D5, D6); remove `ToDoCommand` with "← To do" and the link "← Rules" with its
      `BackCommand`. "Previous" (K) of the findings stays. Verify: `DesignGuidelineTests`; no fixed link left
      (`grep -rn "Content=\"←" src/Yaar.Manager` finds nothing).
- [ ] 1.4 Mark in the side bar (D8). Verify: `ShellTests` for findings from Open pull requests and from To do.
- [ ] 1.5 Design rule and its check (D9): rule and exceptions in `docs/design/ui-guideline.md` sections 6 and 8, the three tests. Verify: each test is red once –
      with "← Rules" put back into `RuleDetailView.xaml`, with a second place that sets `Page`, and with a page template the test does not know.
- [ ] 1.6 Docs: `docs/manual/04-the-window.md` (Back, Alt+←), `docs/manual/08-review.md`, `docs/design/ui-guideline.md` (shell row), roadmap row to
      done. Verify: `build/check-docs.py`, `ManualTests`.
- [ ] 1.7 Owner check on Windows: Open pull requests with a filter → findings → Back; the same with Alt+← and the mouse; nothing cut off at
      960 × 600 and at 125 % and 150 % scaling. Verify: owner.
