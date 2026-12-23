# Design: add-reference-links

## State on 2026-12-22 (read from the source)

Manager, without a link:

| Page | Pull request | Rule |
|---|---|---|
| Last run | column PR | column headers; rule in the side panel of a cell |
| To do | number (only the button "Go through") | id (only the button of the next step) |
| Findings of a pull request | – (button "Open PR … in Azure DevOps") | title of the finding; "Rules in this review" |
| Quality report | "Most notable pull requests" | – (linked in "By rule"); "Group" when it groups by rule |
| Rule effectiveness | – | table and card of the chosen rule |
| Review coverage | "Merged without a review" | column Finding |
| Costs | – | "Rules of the selected month" |
| Performance | – | "Rules, slowest first" |
| Gym | – | "Running and last day" |
| New rules | – | "Covered by" |

YAAR Web, without a link: Last run and Open pull requests (number; only a button "Findings"), Jobs, Findings (rule), Quality report,
Rule effectiveness, Review coverage, Costs, Performance, New rules ("Covered by").

Already linked in the manager: Open pull requests, Run review, Rules, "Last measurement per rule" of the gym, "By rule" of the quality report.

## Decisions

- **D1 One target per kind, everywhere.** Rule id → rule detail in Train (`OpenRule`). Pull request number → its findings (`OpenQueue`) when the
  pull request has a saved review, else `Workflow.Url` in the browser. A review that found nothing opens in YAAR too: a missed problem is reported there
  (decision 136; corrected while building, decision 138). A link that leaves YAAR ends in ↗, so nobody is surprised by the browser. The
  tooltip names the target: "Findings of #42", "Open #42 in Azure DevOps", "Open rule DEMO-001".
- **D2 Number or id is the link, not the row.** A click on the row keeps its meaning (choose, tick). The title stays text: it often holds
  numbers of work items that look like pull requests.
- **D3 Two controls.** `RuleLink` (property `RuleId`) and `PullRequestLink` (property `PullRequest`) in the look of `CellLink`. They find the
  command on the window (`MainViewModel`), so a view gives only the id and no page needs a command of its own. The existing `CellLink`s to rules and pull
  requests are replaced by them. In YAAR Web `RuleLink.razor` and `PullRequestLink.razor` with the repository index of the project.
- **D4 Last run.** `GridTable` learns which column holds pull requests and which headers are rules (`OverviewTable.PullRequests` and `RuleIds` already
  say it). Mark and light stay next to the id. A click on a cell with findings opens the side panel as today.
- **D5 A rule that is not there any more** (old report, renamed) is plain text with the tooltip "Not in the rule folder any more"; this is the
  control's work, so no page can forget it.
- **D6 Rights in YAAR Web.** The page of a rule belongs to Train. For a reviewer, who has no Train, the rule id is a link to its wiki page when the
  project has one, else plain text. The control asks the rights; the page of a rule keeps checking them itself.
- **D7 Fixed check, two stages, both in `ci.yml`.**
  1. *Source* (`DesignGuidelineTests`, `WebDesignTests`): a binding whose last part is `RuleId`, `PullRequest` or another name of a list in the test may
     stand only in one of the two controls. Fast, names file and line. Blind for ids inside a composed text and for tables built from code.
  2. *Rendered* (`tools/Screenshots --check-links` for the manager, the end-to-end tests for YAAR Web): opens every page with the demo data and looks at
     what is on the screen. The ids of the demo rules and pull requests are known; a text that is or starts with one of them outside a link fails.
     This finds what stage 1 cannot see, such as "Last run".
  A page that is missing in stage 2 fails as well: the list comes from `NavigationMap.Entries` and the page table of the guideline.
- **D8 Exceptions are written down, not guessed.** Plain on purpose: the title of the page about this very rule or pull request, a choice (check box,
  drop-down, the list of findings, where a click chooses), names of jobs and progress texts, messages. Each stands in a list in
  `docs/design/ui-guideline.md` section 6 with its reason; the tests read that list. An entry that is not used any more fails.
- **D10 Lines YAAR wrote itself** – the notes and the panel title of "Last run", "Also violates …", rule changes of the quality report – hold ids in the
  middle. `ReferenceTextBlock` turns the ids it knows into links; a number that is no reviewed pull request stays text.
- **D9 Guideline.** Section 6 gets the row "Reference": every id of a rule or a pull request is a `RuleLink` or `PullRequestLink`. So whoever builds the next
  screen reads it before the test says it.

## Not done

- Turning every `#123` in free text into a link: titles and messages hold numbers of work items, so links would lead to the wrong thing.
- Links in the HTML overview and the Markdown exports: they are read outside the manager.
- A link to the measurement or to a single finding: next step, when somebody misses it.

## Risks

- Stage 2 makes the Windows job longer; it reuses the fixture of the screenshots and writes no pictures.
- The accent colour appears more often. In tables `CellLink` already has it; if "Last run" gets too loud, the headers take the link colour only
  under the mouse. Owner decides on the picture.
