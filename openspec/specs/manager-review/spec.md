# manager-review Specification

## Purpose

The Review area of the manager: To do, open pull requests, run review, last run and the finding queue with its decisions (decision 53). Introduced by `add-manager-review`.

## Requirements

### Requirement: To do
"To do" SHALL show the number of undecided findings with "Go through <n> findings", "Run review now" with the last
category and status, the pull requests with undecided findings (number, title, author, findings by severity), the
rules waiting in training (release, improve, untested) and the running jobs.

#### Scenario: Findings waiting
- **WHEN** the last run left 4 undecided findings in 2 pull requests
- **THEN** "To do" shows "Go through 4 findings" and both pull requests

### Requirement: Open pull requests
"Open pull requests" SHALL list the open pull requests into the project's target branch with title, author, last
review, "changed since review" when the source commit moved, findings and decided findings, with the filters "All
open", "Needs decision", "Changed since review" and "Not reviewed", and "Review selected".

#### Scenario: Changed since review
- **WHEN** a reviewed pull request got a new commit
- **THEN** its row says "changed since review" and posting its findings is refused until it is reviewed again

### Requirement: Run review
"Run review" SHALL offer category, status (observe and released, released only, observe only) and the pull requests
(all open, or the selected ones), skip pull requests without a new commit since their last review, show the most model
calls, run as a job with one line per pull request, and be cancellable. It SHALL post nothing.

#### Scenario: Skip unchanged
- **WHEN** two of six pull requests have no new commit since their last review
- **THEN** they are skipped and their saved results stay

### Requirement: Last run
"Last run" SHALL show the overview of the saved reviews per category as on the command line, its notes, "Open as page"
and "Go through all <n> findings".

#### Scenario: Overview
- **WHEN** reviews of three pull requests are saved
- **THEN** "Last run" shows the matrix of pull requests and rules with the findings

### Requirement: Going through findings
The queue SHALL show the undecided findings one at a time, most severe first, with pull request, rule, status, file and
line, the code around the line, and the comment as it will be posted. "Post" (P), "Wrong" (F) and "Skip" (S) SHALL
decide and go to the next finding; "Back" (K) SHALL return to the previous one. An optional reason SHALL be kept.

#### Scenario: Post
- **WHEN** the user presses P on a finding of an unchanged pull request
- **THEN** the comment is posted under the user's account, the decision is stored and the next finding is shown

#### Scenario: Wrong
- **WHEN** the user presses F
- **THEN** the finding becomes a good test case of its rule, the decision is stored and "Measure <rule> again now" is
  offered

### Requirement: Triage decisions
Decisions SHALL be stored per pull request next to the saved review with decision, reason, time and the finding's key
(source commit, rule, file, line), without code or finding text. A decision SHALL count only for the source commit it
was made on.

#### Scenario: New commit
- **WHEN** a pull request is reviewed again after a new commit
- **THEN** its findings are undecided again

### Requirement: Missed problem
"Report a missed problem" SHALL add a bad test case for a rule, file and line of the pull request (as `yade review
missed`).

#### Scenario: Missed problem
- **WHEN** the user reports DEMO-001 at OrderWorker.cs line 11 of pull request 42
- **THEN** a bad case "bad: missed in pull request 42 …" is added to the rule

### Requirement: Pull request link at the finding
The findings page SHALL show next to each finding a button with the number of its pull request that opens it in Azure
DevOps at the file of the finding, also with the key O.

#### Scenario: Finding in a file
- **WHEN** the user presses O on a finding of pull request 42 in `src/Demo/OrderWorker.cs`
- **THEN** the browser opens pull request 42 on its changed files at `/src/Demo/OrderWorker.cs`

#### Scenario: Finding without a file
- **WHEN** the finding names no file
- **THEN** the browser opens the pull request itself

### Requirement: Wiki page of the rule in a finding
A finding SHALL have a button that opens the wiki page of its rule. The manager SHALL find the address from `yade.json`, else from the
code wiki of the rule repository, else from the generated pages in that repository, without writing anything. The comment preview
and the posted comment SHALL have the same link. Without an address the finding SHALL say why.

#### Scenario: No address in yade.json
- **WHEN** the wiki is published in Azure DevOps and `yade.json` has no `wiki.pageUrl`
- **THEN** the button opens the wiki page and the comment links it

#### Scenario: No wiki
- **WHEN** neither a code wiki nor generated pages are found
- **THEN** the finding says why, and the button opens the rule in the manager

#### Scenario: Hyphen in the file name
- **WHEN** the wiki has the page of `DEMO-001.md` as "DEMO 001"
- **THEN** the link leads to "DEMO 001"

### Requirement: Comment on a false positive
"Wrong (false positive)" SHALL ask why the finding is wrong and SHALL store the comment with the finding as a good case in the rule
repository. The manager SHALL bring it to the rule branch in the background and SHALL say how that ended. The name of the person
SHALL NOT be stored.

#### Scenario: Wrong with a comment
- **WHEN** the user clicks "Wrong", writes "The caller logs it." and saves
- **THEN** `evaluation/feedback/<rule>/` has a file with the finding and the comment, and the next finding is shown at once

#### Scenario: No comment
- **WHEN** the field is empty
- **THEN** "Save as false positive" is disabled

#### Scenario: Not published
- **WHEN** the rule folder has no remote or the push is refused
- **THEN** the page says why; the file stays in the rule folder and goes with the next one

### Requirement: Coming back keeps the page
When the manager window becomes active again, the manager SHALL keep the shown page, the chosen finding and typed text, as long as the current project is unchanged.

#### Scenario: Back from the browser
- **WHEN** the user opens the link of the third finding and returns to the manager
- **THEN** the third finding is still shown, with a comment typed before

#### Scenario: Project changed meanwhile
- **WHEN** another project was added to the project file in the meantime
- **THEN** it is in the drop-down, and the page stays

### Requirement: Choosing a finding is steady
Choosing a finding in the list SHALL show the pressed finding and SHALL NOT move the list; list and finding SHALL scroll on their own.

#### Scenario: Findings of different length
- **WHEN** the user clicks a short finding after a long one
- **THEN** the clicked finding is chosen, shown from its top, and the list stays where it was

### Requirement: To do by area
"To do" SHALL show one block for Review (pull requests with undecided findings, "Run review now") and one for Train (rules with their next
step), each with a link to its area. A line SHALL have exactly one button for its next step. "Go through n findings" SHALL be the only
primary button of the page.

#### Scenario: Open the area
- **WHEN** the user clicks "Open Train"
- **THEN** the area Train opens with "Rules"

#### Scenario: Nothing to do
- **WHEN** no finding and no rule waits
- **THEN** the page says "Nothing waits for you."

### Requirement: Starting a review needs model access
Without model access the manager SHALL NOT show the actions that start a review ("Run review now", "Review selected", "Start review",
"Run again", reviewing new pull requests from the quality report). Open pull requests, findings that exist and their decisions
SHALL stay usable; "Measure … again now" SHALL NOT be shown.

#### Scenario: Existing findings
- **WHEN** a stored review has open findings and model access was removed
- **THEN** the user can go through them and post, reject or skip

#### Scenario: Open pull requests
- **WHEN** "Open pull requests" is shown without model access
- **THEN** the pull requests are listed and no review can be started

### Requirement: Rules in this review
The finding queue SHALL show for the pull request of the current finding what every rule of the review did: the number of
findings, "nothing found", "no matching file" or "failed", rules with findings first.

#### Scenario: Three rules
- **WHEN** a review of pull request 42 ran DEMO-001 with 2 findings, DEMO-003 without a finding and DEMO-004 without a matching file
- **THEN** the queue shows "Rules in this review: DEMO-001 2 findings · DEMO-003 nothing found · DEMO-004 no matching file"

#### Scenario: Older review
- **WHEN** the review was saved before the rules of a review were recorded
- **THEN** the line is not shown

### Requirement: Numbers on To do
To do SHALL show the share of pull requests reviewed in the last 8 weeks with a critical or major finding of a released rule,
compared with the 8 weeks before, with a link to the quality report, and the cost and model calls of today's reviews, read from
the saved reviews without a call to Azure DevOps.

#### Scenario: Quality improved
- **WHEN** 1 of 3 pull requests reviewed in the last 8 weeks and 1 of 2 in the 8 weeks before had a critical or major finding
- **THEN** To do shows "33 %" and "▼ 17 pts against the 8 weeks before · 3 PRs"

#### Scenario: Today
- **WHEN** two reviews today cost 0.10 and 0.05 USD with 3 model calls
- **THEN** To do shows "0.15 USD" and "3 model calls in reviews"
