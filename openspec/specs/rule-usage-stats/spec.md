# rule-usage-stats Specification

## Purpose

Shows per rule whether it is ever used in reviews: whether it applied to the changed files, whether the model found
something, and what it cost, so rules that only spend tokens can be narrowed, made cheaper or switched off.

## Requirements

### Requirement: Every review records its rule outcomes locally
A review over several rules (`yaar review run` without `--rule`) SHALL write one record with one entry per rule it
ran, without network access. Each entry SHALL carry the rule id, the outcome (`not-applicable`, `checked`, `finding`,
`error`), the number of findings, the model, input and output tokens and the cost when known.

#### Scenario: Rule without matching files
- **WHEN** a review runs a rule whose `applies_to` matches none of the changed files
- **THEN** its entry has outcome `not-applicable`, 0 tokens and no model call was made

#### Scenario: Rule checked without finding
- **WHEN** the model is asked for a rule and answers with no finding
- **THEN** its entry has outcome `checked`, 0 findings and the tokens of that call

### Requirement: Records identify the review but hold no code or people
Each record SHALL carry a unique id, the time, the repository and pull request id, the source commit, the commit of
the rule repository and whether it ran locally or in a pipeline. It SHALL NOT contain code, finding text, file names
of the code or names of people.

#### Scenario: Content of a record
- **WHEN** a review with findings writes its record
- **THEN** the record holds ids, commits, counts, models, tokens and cost, and none of the finding messages, code
  lines or changed file names

### Requirement: Recording is optional and never breaks a review
Recording SHALL be skipped for single-rule runs and when the rule repository switches it off, and a failure to record
SHALL NOT change the review result.

#### Scenario: Recording cannot fail the review
- **WHEN** the record cannot be written (for example the outbox folder is not writable)
- **THEN** the review result is the same as without recording and a warning names the folder

#### Scenario: Single-rule runs are not recorded
- **WHEN** a review runs with `--rule <id>`
- **THEN** no record is written

#### Scenario: Rule folder without a remote
- **WHEN** the rule folder has no remote `origin`
- **THEN** no record is written and the review prints
  `Usage statistics: not recorded, the rule folder has no remote 'origin' to collect them into.`

#### Scenario: Switched off in the rule repository
- **WHEN** the rule repository's `yaar.json` has `"stats": { "enabled": false }`
- **THEN** reviews write no records

### Requirement: Collecting is a separate command that can run unattended
`yaar stats collect [--project <name>]` SHALL move every record of the local outbox into the rule repository, on the
branch `yaar-stats`, one file per record, and remove a record from the outbox only after it was pushed. It SHALL NOT
change the rule branch or the user's working copy, SHALL need no input and SHALL return exit code 0 when everything
was collected, so a task scheduler or a pipeline step can run it.

#### Scenario: Records are pushed and the outbox is emptied
- **WHEN** the outbox holds three records of a project and `yaar stats collect --project demo` runs
- **THEN** the branch `yaar-stats` of the project's rule repository has three new record files, the outbox is empty
  and the command prints `3 records collected into <rule repository> (yaar-stats)`

#### Scenario: Branch does not exist yet
- **WHEN** the rule repository has no branch `yaar-stats`
- **THEN** collect creates it without the rule files and pushes the records there

#### Scenario: Running twice stores nothing twice
- **WHEN** a record was pushed but could not be removed from the outbox, and collect runs again
- **THEN** the record is not stored a second time and is removed from the outbox

#### Scenario: Several computers collect at the same time
- **WHEN** another collect pushed to `yaar-stats` in between
- **THEN** collect fetches, adds its records on top and pushes again; no record is lost

#### Scenario: No access to the rule repository
- **WHEN** the push is refused or the rule repository cannot be reached
- **THEN** the records stay in the outbox, the command names the reason and returns a non-zero exit code

### Requirement: Usage per rule
`yaar stats show [--project <name>] [--since <yyyy-MM-dd>] [--json]` SHALL read the branch `yaar-stats` and print one
row per rule that is in review (enabled, `observe` or `released`): reviews, applicable, checked without finding, with
finding, findings, tokens, cost in USD and the date it last applied. Rules in review without any record SHALL appear
with 0.

#### Scenario: Rule in review without records
- **WHEN** a rule in review appears in no record
- **THEN** its row shows 0 reviews

#### Scenario: Records not collected yet are counted
- **WHEN** the local outbox holds records of this rule repository that were not collected yet
- **THEN** they are counted too and the title says how many are not collected yet

#### Scenario: Machine-readable output
- **WHEN** `--json` is given
- **THEN** the same rows are printed as JSON, one object per rule

### Requirement: Rules without use are marked
Once a rule has at least `stats.minReviews` reviews (default 20), `yaar stats show` SHALL mark it `never applicable`
when it never applied, and `no finding` when it applied but never found anything.

#### Scenario: Rule that never applies
- **WHEN** a rule was part of 25 reviews and was `not-applicable` in all of them
- **THEN** its row shows 25 reviews, 0 applicable and the mark `never applicable`

#### Scenario: Rule that costs tokens without findings
- **WHEN** a rule was `checked` in 30 of 30 reviews with no finding
- **THEN** its row shows 30 applicable, 0 with finding, the tokens and cost of those calls and the mark `no finding`

#### Scenario: Too few reviews
- **WHEN** a rule has fewer reviews than `stats.minReviews`
- **THEN** its row has no mark

### Requirement: The manager collects after every review run
When a review run of the manager ends (by hand, scheduled or batch), the manager SHALL collect the usage records of
that project into the branch `yaar-stats` of its rule repository, once per run. A failure SHALL NOT change the run's
result; the records SHALL stay in the outbox for the daily collection.

#### Scenario: Run over three pull requests
- **WHEN** a review run over three pull requests ends and the user may push to the rule repository
- **THEN** the branch `yaar-stats` has three new record files from one push and the outbox is empty

#### Scenario: Offline
- **WHEN** a review run ends and the rule repository cannot be reached
- **THEN** the run is shown as done, its log has a warning that names the reason, and the records stay in the outbox

#### Scenario: Daily collection catches up
- **WHEN** records stayed in the outbox and the daily collection time is reached
- **THEN** the daily collection pushes them
