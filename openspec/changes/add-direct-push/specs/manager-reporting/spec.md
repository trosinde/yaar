## ADDED Requirements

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
