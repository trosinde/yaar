# manager-reporting Specification

## Purpose

The Reporting area of the manager: quality report, rule effectiveness, review coverage and their parts (decision 56). Introduced by `add-manager-reporting`.

## Requirements

### Requirement: Quality report
The quality report SHALL list the pull requests of a period, review the new ones after a question with an estimate
(completed with released rules, open with observe and released, unchanged skipped), and show for released findings:
share with critical or major, findings per pull request, cost, pull requests per month by worst finding, findings by
level, hotspots by path, a table by rule and the most notable pull requests; it SHALL export as Markdown.

#### Scenario: Second run
- **WHEN** the report was reviewed and nothing changed
- **THEN** no pull request is new and nothing is reviewed again

### Requirement: Rule effectiveness
Rule effectiveness SHALL show per rule in review the reviews, applicable share, findings, the user's decisions with
precision, cost and, on request, the states of the posted comment threads, with the marks ready for released, noisy,
works, never applicable and no finding.

#### Scenario: Ready observe rule
- **WHEN** an observe rule was applicable on as many pull requests as required and its precision reaches the threshold
- **THEN** it is marked "ready for released" and the panel offers "Release as released"

### Requirement: Release thresholds
`yade.json` SHALL accept under `release` the values `minPullRequests`, `minPrecision`, `noisyPrecision` and per-rule
values under `rules`. Releasing an observe rule as released that is not ready SHALL ask whether to release anyway.

#### Scenario: Per rule
- **WHEN** `release.rules.DEMO-003.minPullRequests` is 1
- **THEN** DEMO-003 needs one applicable pull request, other rules the global value

### Requirement: Review coverage
Review coverage SHALL count the completed pull requests of a period, those with a vote of the reviewer group (or of
anyone but the author without a group), per month, and list those merged without such a review where YADE found
critical or major, with their path; persons SHALL not be ranked.

#### Scenario: Group vote
- **WHEN** pull request 41 was approved by the group and 40 only by its author
- **THEN** one of two has a review and the critical finding of 40 is listed

### Requirement: Team report on the rule repository
The manager SHALL offer a report "Costs and usage (team)" that reads the branch `yade-stats` and the gym results under
`evaluation/results/` of the rule branch from the rule repository (not the working copy) and shows per rule and per
month: review runs, applicable, findings, execution cost, training cost and total cost, with a filter for period and
category. Records of this computer not collected yet SHALL be counted and named in the title.

#### Scenario: Data is fetched before the report
- **WHEN** the report is opened and the last fetch is older than 5 minutes, or the user presses "Refresh"
- **THEN** both branches are fetched first and the title shows the time of the data

#### Scenario: Rule repository not reachable
- **WHEN** the fetch fails
- **THEN** the report shows the last fetched state and the warning `Rule repository not reachable, data of <time>`

#### Scenario: Costs of two users
- **WHEN** two users reviewed and one of them measured a rule, and both pushes are on the rule repository
- **THEN** the report on a third computer shows the reviews of both users and the training cost of the measurement

#### Scenario: Rule only trained
- **WHEN** a rule was measured in the gym but is not in review yet
- **THEN** its row shows 0 review runs and the training cost

### Requirement: Training cost on the command line
`yade stats show` SHALL add the column `training USD` per rule from the gym results of the rule branch.

#### Scenario: JSON
- **WHEN** `yade stats show --json` runs
- **THEN** every object has `trainingUsd`

### Requirement: Cost overview for training and rule execution
The team report SHALL open with a cost overview over the chosen period: total cost of rule execution (reviews), total
cost of training (gym), and their sum, then the same per month, per rule and per model. Every amount SHALL be marked
as an estimate from the price list (`models.json`, date of the prices), and the number of model calls without a price
(for example GitHub Copilot models) SHALL be shown next to it. The overview SHALL be exportable as Markdown and CSV.

#### Scenario: Overview for a quarter
- **WHEN** the owner chooses the period 1.1.–31.3. and the rule repository holds reviews and gym results in it
- **THEN** the first lines show execution USD, training USD and total USD, followed by one row per month, per rule and
  per model

#### Scenario: Calls without a price
- **WHEN** some runs used a model without a price
- **THEN** their tokens are counted, their cost is not, and the overview says `<n> calls without price`

#### Scenario: Export
- **WHEN** the owner exports the overview
- **THEN** a Markdown file and a CSV file with the same numbers are written

### Requirement: Expected monthly cost of rule execution
The cost overview SHALL show per month the cost of rule execution and, for the running month and the next month, the
expected cost: the running month extrapolated from its cost so far and the days passed, the next month as the mean of
the last three full months, both next to the cost per reviewed pull request and the number of reviewed pull requests
per month they rest on. Expected values SHALL be marked as forecast and SHALL NOT be shown with fewer than 14 days of
records.

#### Scenario: Forecast after three months
- **WHEN** the records cover January to March with 120, 150 and 180 USD and it is 10 April with 60 USD so far
- **THEN** April shows 60 USD so far and about 180 USD expected, May shows 150 USD expected, each with the cost per
  reviewed pull request and the pull requests per month

#### Scenario: Too little data
- **WHEN** the records cover fewer than 14 days
- **THEN** the months show actual cost only and the forecast says `not enough data yet`

### Requirement: Year view for the budget
The cost overview SHALL be cascaded: year, then its months, then rules, then models, each level with execution,
training and total. It SHALL list every year with data, past years with their actual cost only. For the running year it SHALL show the actual cost so far, the projection of the remaining months and the expected
total of the year; for the next year a projection of the whole year. Both SHALL be separate for execution and
training, end in one total, and be marked as projection.

#### Scenario: Budget during the year
- **WHEN** it is October and January to September are recorded
- **THEN** the running year shows the actual cost January to September, the projection October to December and the
  expected total, the next year shows its projection, each for execution, training and total, and the year opens
  into its months

#### Scenario: Past years
- **WHEN** the rule repository holds data of 2026 and 2027 and it is 2028
- **THEN** 2026 and 2027 show their actual cost per month, rule and model without projection, 2028 shows actual plus
  projection, and 2029 shows its projection

#### Scenario: Drill down
- **WHEN** the owner opens a month
- **THEN** its rules are listed with execution, training and total, and a rule opens into its models

### Requirement: Development cost per rule
The cost overview SHALL show per month and year the rules created and released and the mean training cost per created
and per released rule, and SHALL forecast training as new rules per month × mean training cost per created rule. Each
year SHALL end in one expected total of execution plus training.

#### Scenario: Created and released
- **WHEN** a rule file was first committed on the rule branch in March and set to `released` in April
- **THEN** it counts as created in March and released in April, with the cost of all its gym results

#### Scenario: Mean cost per rule
- **WHEN** 12 rules were created in the last three months with 36 USD training cost in total, 8 of them released
- **THEN** the overview shows 3.00 USD per created rule and 4.50 USD per released rule

#### Scenario: Planned rules for the budget
- **WHEN** the owner enters 60 new rules for next year and the mean is 3.00 USD per created rule
- **THEN** the next year's training budget is 180 USD and the expected total of the year is execution plus 180 USD

#### Scenario: Year total
- **WHEN** the owner looks at a year
- **THEN** execution and training are shown per month and per year apart, followed by one expected total for the year

### Requirement: Costs read in few git commands
Reading the costs SHALL NOT start a git command per rule.

#### Scenario: Many rules
- **WHEN** the rule repository has 60 rules
- **THEN** two git commands read when every rule was created and released

### Requirement: Fixed before merge
The quality report SHALL show the share of findings of the released rules in earlier commits of completed pull requests that are
gone in the review at the merge commit, with the findings and pull requests it rests on: as a card, as the column "Fixed before
merge" of the table by rule and in the Markdown export.

#### Scenario: Finding gone before the merge
- **WHEN** a completed pull request was reviewed at commit a with findings of DEMO-001 in `src/A.cs` line 10 and of DEMO-004 in `src/B.cs`, and at its merge commit c with a finding of DEMO-001 in `src/A.cs` line 12
- **THEN** the report counts 2 earlier findings, 1 gone, and the table by rule shows DEMO-004 "100 % (1 of 1)" and DEMO-001 "0 % (0 of 1)"

#### Scenario: No earlier review
- **WHEN** every completed pull request of the period was reviewed only at its merge commit
- **THEN** the card shows "–" and "no completed PR was reviewed at an earlier commit"

### Requirement: Review history
YADE SHALL keep one saved review per pull request and source commit, at most 20 per pull request, besides the latest review.

#### Scenario: Review saved before the history
- **WHEN** a pull request has only a review saved before this change
- **THEN** that review counts as the latest one of its history and the report still opens

### Requirement: Compare periods
With "Compare periods" the quality report SHALL read the period of the same length before from the saved reviews only, show the
change of the share of pull requests with critical or major in points, the trend per rule and the commits of the rule repository
that changed a rule in the period.

#### Scenario: Quality got better
- **WHEN** 30 % of the reviewed pull requests had critical or major findings before and 10 % in the period, and DEMO-001 found something in 3 of 10 applicable pull requests before and in 1 of 10 now
- **THEN** the card says "▼ 20 pts against <period before>" and the column Trend shows "▼ 30 → 10 %" for DEMO-001

#### Scenario: Nothing reviewed before
- **WHEN** no pull request of the period before has a saved review
- **THEN** the card says "no reviewed PR in <period before>", the rules show "new", and nothing is reviewed

#### Scenario: Rule changed in the period
- **WHEN** a commit of 2026-12-03 "Narrow applies_to of DEMO-001" changed `rules/code/no-silent-catch.md`
- **THEN** "Rule changes in the period" lists "2026-12-03 · DEMO-001 · Narrow applies_to of DEMO-001"

### Requirement: Group by team
With teams in `reporting.teams` of `yade.json` the quality report SHALL offer "Group by" path or team and the review coverage SHALL
name the team of each finding; a file SHALL belong to the team with the longest matching path. Nothing SHALL be grouped by person.

#### Scenario: Findings by team
- **WHEN** the teams are "Weighing: src/Weighing/" and "Tare: src/Weighing/Tare/" and a finding is in `src/Weighing/Tare/Drift.cs`
- **THEN** "Group by team" counts it for Tare, and a finding in `src/Lims/Upload.cs` for "no team"

#### Scenario: Teams typed in the settings
- **WHEN** Settings › Projects gets "Weighing: src/Weighing, \src\Tare\" in Teams in the reports and is saved
- **THEN** `yade.json` has `reporting.teams` with the paths "src/Weighing/" and "src/Tare/"

#### Scenario: Wrong line
- **WHEN** the teams text has the line "Weighing src/Weighing/"
- **THEN** nothing is saved and the settings say "write one team per line as name: path, path"

### Requirement: Mine
The quality report and the review coverage SHALL offer "Mine", which keeps only the pull requests whose author is the person
signed in to Azure DevOps, and SHALL say whose pull requests are shown. No report SHALL show numbers per other person.

#### Scenario: Own pull requests
- **WHEN** Ada Example is signed in and ticks "Mine" on the review coverage of a period with two pull requests of hers and one of Ben Example
- **THEN** the report counts 2 completed pull requests and says "Only pull requests of Ada Example"

#### Scenario: Command line
- **WHEN** `yade report quality --project demo --mine` runs
- **THEN** the report covers only the pull requests of the person signed in to Azure DevOps

### Requirement: Report housekeeping
Rule effectiveness SHALL offer "Collect statistics now" and say how many usage records of this computer are not collected yet;
the checklist of an observe rule SHALL name comment threads that are still active; the quality report SHALL export an HTML page
next to the Markdown file.

#### Scenario: Records waiting
- **WHEN** 3 usage records of this computer are not in the branch `yade-stats`
- **THEN** rule effectiveness says "3 usage records of this computer not collected yet", and "Collect statistics now" moves them

#### Scenario: Active threads
- **WHEN** comment threads were read and 2 threads of an observe rule are active
- **THEN** its checklist shows "2 threads still active · read them before you decide" and "ready for released" is unchanged

#### Scenario: HTML
- **WHEN** the quality report is exported
- **THEN** a Markdown file and an HTML page with "Quality report · demo" are written
