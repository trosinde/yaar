# rule-discovery Specification

## Purpose

Finding new rules in the review comments of chosen people: scan, collecting and the skill that reads them (decision 66). Introduced by `add-rule-discovery`.

## Requirements

### Requirement: Reviewer scan without numbers per person
YADE SHALL list everyone who opened a review thread in the completed pull requests of a period, alphabetically and
without counts, and SHALL leave out YADE's own comments, bots, system threads, short remarks and the author's threads in
their own pull request.

#### Scenario: Mixed threads
- **WHEN** a pull request of "Ana Author" has threads by two reviewers, by Ana, by a build bot, a "LGTM" and a YADE comment
- **THEN** the scan lists the two reviewers alphabetically and nobody else, without numbers

### Requirement: Chosen people in yade.json
The people whose comments rule discovery reads SHALL be kept in `discovery.reviewers` of `yade.json`; a tick in the
manager SHALL save the list at once, and the command line SHALL read the same list.

#### Scenario: Tick
- **WHEN** the user ticks "Zoe Reviewer" on Train › New rules
- **THEN** `yade.json` lists her under `discovery.reviewers` and `yade rules discover collect` uses her

### Requirement: Collected comments stay local and name no one
Collecting SHALL keep only threads opened by chosen people, SHALL write them to the local data folder without any
name, SHALL stop when nobody is chosen, and SHALL add only new threads with `--since-last`.

#### Scenario: Nobody chosen
- **WHEN** `discovery.reviewers` is empty and no `--reviewers` is given
- **THEN** collecting stops with a hint where to choose people

#### Scenario: Since last
- **WHEN** collecting runs again with `--since-last` and no pull request was closed since
- **THEN** no comment is new and the file keeps the comments of the last run

### Requirement: Candidates by the skill
The skill `yade-rule-discovery` SHALL show the estimate before it reads the comments, SHALL group them into candidates
with the thresholds of `yade.json`, SHALL not create a rule an existing rule covers, SHALL write only chosen candidates
as English drafts and SHALL keep its protocol without names or comment texts.

#### Scenario: Covered candidate
- **WHEN** a candidate matches an existing rule
- **THEN** no draft is written and the comments are offered as cases for that rule
