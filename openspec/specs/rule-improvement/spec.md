# rule-improvement Specification

## Purpose

Improving an existing rule from findings with code and from cases the rule missed. Introduced by `add-rule-improvement`.

## Requirements

### Requirement: Findings with code
`yade review show` SHALL print every finding of the saved review with its fix and the code around the finding line from
the source commit, the finding line marked `>>`, and SHALL send nothing to Azure DevOps.

#### Scenario: One finding
- **WHEN** a review of pull request 42 found DEMO-001 at `src/Demo/OrderWorker.cs:11` and `show --context 2` runs
- **THEN** it prints the heading of finding 1, `Fix: Log it.`, lines 9 to 13 and `>>   11 |` before the catch line

### Requirement: Missed problem
`yade review missed` SHALL add a bad case of the pull request for the given rule, file and line.

#### Scenario: Missed line
- **WHEN** `missed --rule DEMO-001 --file src/Demo/OrderWorker.cs --line 13` runs after a review of pull request 42
- **THEN** `evaluation/expected-findings.md` has a case with `expect: finding` and `line: 13` under DEMO-001

#### Scenario: Unknown rule
- **WHEN** the rule id is not in the rule folder
- **THEN** nothing is written and the error names the rule

### Requirement: Improvement run posts nothing
A review run with only draft rules SHALL say that nothing is posted and SHALL point to show, false-positive and missed.

#### Scenario: Draft rule
- **WHEN** `yade review run --rule DEMO-001` runs and DEMO-001 is draft
- **THEN** the last line starts with `Rule improvement: nothing is posted.`
