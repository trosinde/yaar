## Purpose
Lets the owner run all open pull requests of a project against the rules of one category and status with one
confirmation and see the result as one matrix of pull requests and rules.

## ADDED Requirements

### Requirement: Rule selection by category and status
`yaar review run` SHALL accept `--category <name>` and `--status <observe|released>` and run only enabled rules that
match both; without `--status` observe and released rules run. Both SHALL combine with `--set` and SHALL be refused
together with `--rule`. An unknown category or status SHALL be refused with the allowed values.

#### Scenario: Category and released
- **WHEN** category `code` has DEMO-001 `released`, DEMO-003 `observe` and DEMO-004 `released`
- **AND** the user runs `yaar review run --project demo --pr 42 --category code --status released`
- **THEN** the line `Rules:` names DEMO-001 and DEMO-004 only

#### Scenario: Category only
- **WHEN** the user runs `yaar review run --project demo --pr 42 --category code`
- **THEN** DEMO-001, DEMO-003 and DEMO-004 run

#### Scenario: Usage statistics
- **WHEN** a review runs with `--category`, `--status` or `--set` (not `--rule`)
- **THEN** its usage is recorded like any review over several rules (decision 37)

#### Scenario: Nothing left
- **WHEN** no enabled rule matches the filters
- **THEN** the command names the filters, says that no rule matches and makes no model call

### Requirement: Result matrix
`yaar review overview --pr <id>[,<id>…]` SHALL read the saved reviews of these pull requests without a model call and
print a matrix with one row per pull request and one column per rule, the columns `Findings` and `USD`, and a last row
with the hits per rule.

#### Scenario: Cell symbols
- **WHEN** a rule found nothing, did not apply, found problems or could not run in a pull request
- **THEN** its cell shows `✓`, `–`, the most severe symbol (`🔴` critical, `🟡` major, `⚪` minor) with the number of
  findings, or `×`

#### Scenario: Hits and observe rules
- **WHEN** the overview is printed
- **THEN** the last row shows per rule the pull requests with a finding / the pull requests checked, and observe rules
  are marked `ᵒ` in their column title

#### Scenario: Not reviewed
- **WHEN** a pull request asked for has no saved review
- **THEN** it is named as "not reviewed"

#### Scenario: Default shows only what needs attention
- **WHEN** the user runs `yaar review overview` without `--all`
- **THEN** it prints a status line (pull requests with findings, clean, no rule applies, errors), a table with only the
  pull requests that have findings and only the rules with a hit, a first column with the most severe finding per pull
  request, and below it one line each for clean pull requests, pull requests no rule applies to, errors and rules
  without a hit

#### Scenario: Full matrix
- **WHEN** the user adds `--all`
- **THEN** every pull request is a row and every rule a column

#### Scenario: New since the last overview
- **WHEN** a finding or a pull request was not in the previous overview of the same project and filters
- **THEN** it is marked `new`

#### Scenario: Matrix
- **WHEN** pull request 42 has one critical finding of DEMO-003 and two major findings of DEMO-004
- **THEN** its row shows `✓`, `🔴 1`, `🟡 2` and `🔴 1 · 🟡 2`

#### Scenario: Sorting
- **WHEN** the overview covers pull requests with critical findings, without findings and with an error
- **THEN** the rows are ordered critical first, then major, minor, clean, error

### Requirement: Batch of pull requests with one confirmation
The skill `yaar-review-batch` SHALL ask for the category (or all), then the status (observe and released by default,
or one of them), take the open pull requests into the project's target branch or the ones the user names, ask once
for the whole batch with the most model calls it can take (pull requests × matching rules), and then work through the
pull requests without asking.

#### Scenario: Start
- **WHEN** the user asks to run the open pull requests of a project against the rules of category `code`
- **THEN** the skill shows the matching rules, the pull request list and the number of calls, and asks once

### Requirement: Short result, nothing posted
The skill SHALL NOT run `yaar review apply` in the batch. Per pull request it SHALL show only one progress line; at the
end it SHALL show the matrix of `yaar review overview` unchanged and offer the details per pull request or cell.

#### Scenario: Progress
- **WHEN** a pull request of the batch was reviewed
- **THEN** the skill shows one line: `[2/4] #42 Add order worker · 3 findings · 0.006 USD`

#### Scenario: Model source or host down
- **WHEN** two pull requests in a row end with an error that concerns everything (network, sign-in, model source)
- **THEN** the batch stops and the matrix so far is shown
