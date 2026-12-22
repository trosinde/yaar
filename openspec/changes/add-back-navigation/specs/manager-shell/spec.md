## ADDED Requirements

### Requirement: Back to the page before
The window SHALL offer one Back that leads to the page shown before, whatever way the current page was opened, and SHALL name that page. It SHALL
stand at the same place above every page and SHALL NOT be shown when there is no page before. Alt+← and the back button of the mouse SHALL do the
same. No page SHALL have a link of its own that leads back to a fixed page.

#### Scenario: Findings from the list
- **WHEN** the user opens the findings of pull request 42 from "Open pull requests"
- **THEN** "← Open pull requests" stands above the title, and a click shows that list

#### Scenario: Findings from To do
- **WHEN** the user opens the same findings from "To do"
- **THEN** "← To do" stands above the title

#### Scenario: Rule from a report
- **WHEN** the user opens a rule from "Quality report" and presses Alt+←
- **THEN** "Quality report" is shown, not "Rules"

#### Scenario: Several steps
- **WHEN** the user goes from "Last run" to the findings and from there to the gym with "Measure again"
- **THEN** Back shows the findings, and Back again shows "Last run"

#### Scenario: Wrong click in the side bar
- **WHEN** the user clicks "Last run" in the side bar while the findings of pull request 42 are shown
- **THEN** "← Findings of #42" leads back to them

#### Scenario: First page
- **WHEN** the manager has just started
- **THEN** no Back is shown

#### Scenario: Another project
- **WHEN** the user chooses another project
- **THEN** no Back is shown, because the pages before belong to the other project

### Requirement: Back shows the page as it was left
Back SHALL show the page with the filter, ticked rows, tab, chosen entry and typed text it had, and with numbers read again.

#### Scenario: Filtered list
- **WHEN** the user filters "Open pull requests" by "Needs decision", ticks two pull requests, opens a third one, decides one finding and goes back
- **THEN** the filter is still "Needs decision", the two are ticked, the third one is in view, and its number of open findings is one lower

#### Scenario: Comment not finished
- **WHEN** the user types a comment at the third finding, opens the rule and goes back
- **THEN** the third finding is shown with the comment

### Requirement: Back is checked in every pull request
The pipeline SHALL fail when a view of the manager has a fixed way back that is not an exception in the UI guideline, when a page is shown without a step in the
history, or when Back from any page does not lead to the page it was opened from.

#### Scenario: Fixed link comes back
- **WHEN** a pull request adds a link "← Rules" to a view
- **THEN** the build fails and names the file and the line

#### Scenario: New page
- **WHEN** a pull request adds a page to the navigation or below a page
- **THEN** Back from it and to it is tested without a change of the test, or the build fails because the test cannot open it
