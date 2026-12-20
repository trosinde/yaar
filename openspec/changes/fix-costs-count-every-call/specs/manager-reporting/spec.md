## MODIFIED Requirements

### Requirement: Cost overview for training and rule execution
The team report SHALL open with a cost overview over the chosen period: total cost of rule execution (reviews), total
cost of training (gym), and their sum, then the same per month, per rule and per model, marked as an estimate from the
price list (`models.json`, date of the prices). Every model call SHALL count, whatever the status of the rule.
Execution SHALL be split into released and observe by the status at run time. The overview SHALL export as Markdown
and CSV.

#### Scenario: Overview for a quarter
- **WHEN** the owner chooses the period 1.1.–31.3. and the rule repository holds reviews and gym results in it
- **THEN** the first lines show execution USD, training USD and total USD, followed by one row per month, per rule and
  per model

#### Scenario: Observe rules cost money
- **WHEN** all rules of the project are `observe` and the review runs called the models 900 times
- **THEN** execution shows the cost of the 900 calls, all of it under "observe"

#### Scenario: Rule tests count
- **WHEN** a rule was improved with five single-rule runs
- **THEN** their cost is part of execution and is listed under the rule

#### Scenario: Calls without a price
- **WHEN** some runs used a model without a price
- **THEN** their tokens are counted, their cost is not added as 0, and the overview says `<n> calls without price`

#### Scenario: Export
- **WHEN** the owner exports the overview
- **THEN** a Markdown file and a CSV file with the same numbers, including the calls without price, are written

## ADDED Requirements

### Requirement: Unknown cost is never zero
A call without a stored cost SHALL be priced from its tokens with the current price list when the overview is built.
Calls that stay without a price SHALL never count as 0: every amount SHALL be followed by their number and models.

#### Scenario: Calls without a price are named
- **WHEN** 37 calls of model `vendor/model-x` have no price
- **THEN** the amount reads `12.40 USD + 37 calls without price` and the note names `vendor/model-x` and "Settings ›
  Models › Update pricing"

#### Scenario: Price added later
- **WHEN** calls of November ran without a price and the owner sets the price in December
- **THEN** the November cost is computed from the stored tokens and no call of November is listed without price

#### Scenario: Review run header
- **WHEN** one rule of a review run had no price
- **THEN** the header shows the priced sum and `+ 1 call without price`, never `? USD`


### Requirement: Monthly cost chart
The cost overview SHALL show above its tables one stacked bar per month of the selected year: execution and training
in two colours of the token set, the running month marked `*` with its expected value drawn as an outline, the next
month as forecast. Months with calls without price SHALL carry a mark. Clicking a bar SHALL select the month in the
tables.

#### Scenario: Year with training and execution
- **WHEN** October has 80 USD execution and 20 USD training
- **THEN** its bar shows both parts stacked to 100 USD with the values in the tooltip

#### Scenario: Running month
- **WHEN** it is 10 December with 60 USD so far and 180 USD expected
- **THEN** December shows a filled bar of 60 USD inside an outline of 180 USD and the label `Dec 2026*`

#### Scenario: Select a month
- **WHEN** the owner clicks the bar of November
- **THEN** the months table selects November and the rules of November are listed
