## ADDED Requirements

### Requirement: Estimate before paid work
Before YAAR Web queues a review started by hand or a measurement of a rule, it SHALL show the most model calls of that work
and an estimate in USD, and SHALL queue the work only after the admin clicks "Start". "Cancel" SHALL queue nothing. The
estimate SHALL come from the project's own earlier model calls; when the project has none with a price, the page SHALL show
the calls and "no cost data yet – the first runs set it" instead of a USD figure, never "0.00 USD".

#### Scenario: Review selected
- **WHEN** a project admin selects two open pull requests and clicks "Review selected"
- **THEN** the page shows "Review 2 pull requests? At most <N> model calls · about <X> USD" with "Start" and "Cancel", and the
  list of jobs is unchanged

#### Scenario: Start after the estimate
- **WHEN** the admin clicks "Start" on that confirmation
- **THEN** two review jobs are queued and the page opens Jobs

#### Scenario: Measure a rule
- **WHEN** a project admin clicks "Measure" for a rule on Train or on its gym page
- **THEN** the page shows "Measure <rule id>? At most <N> model calls · about <X> USD" with "Start" and "Cancel", and only
  "Start" queues the measurement

#### Scenario: No cost data yet
- **WHEN** a project without any priced model call asks for an estimate
- **THEN** the confirmation shows "At most <N> model calls · no cost data yet – the first runs set it"

#### Scenario: Confirmation does not fit the request
- **WHEN** a "Start" arrives whose selection differs from the estimated one, or comes from a person who may not start the work
- **THEN** nothing is queued and the page shows the estimate for the current selection again, or "You have no access to this
  page." for the person without the right

### Requirement: Today's cost of the project
To do SHALL show admins of the project and server admins what the project's model calls cost today, reviews and gym together,
with the number of calls; calls without a price SHALL be named, never added as 0. Reviewers SHALL see no money.

#### Scenario: Admin
- **WHEN** a project admin opens To do after reviews today
- **THEN** a card "Today" shows "<X> USD · <N> model calls"

#### Scenario: Reviewer
- **WHEN** a reviewer opens To do
- **THEN** the card "Today" is not shown
