# gym-improve Specification

## Purpose

Lets the owner improve a rule that fails gate 1 in the same order every time, without repeating attempts.

## Requirements

### Requirement: Fixed order of checks
The skill `yade-gym-improve` SHALL check a rule that fails gate 1 in this order and stop at the first check that
applies: overlap with another rule, too specific or too general, the test case.

#### Scenario: Overlap
- **WHEN** another rule finds the same problem
- **THEN** the skill proposes to merge the two rules or to retire one and does not tune the rule text

#### Scenario: Too specific
- **WHEN** the bad case is missed and the findings do not mention the problem
- **THEN** the skill says "too specific", names the run that shows it and proposes a more general rule text as a diff

#### Scenario: Too general
- **WHEN** findings land at the wrong place or on a good case
- **THEN** the skill says "too general", names the run that shows it and proposes sharper `Fail when` or `Do not flag`
  text as a diff

#### Scenario: The case is the problem
- **WHEN** neither overlap nor a too specific or too general rule explains the misses
- **THEN** the skill writes synthetic cases with the user and adds them with `yade gym add-case`, a bad case and where
  possible a similar good case

### Requirement: Nothing without agreement
The skill SHALL edit a rule file only after the user agreed to the shown diff, SHALL ask before every model call with
the number of calls, and SHALL never change `status`, `model`, `level` or `severity`, push or post.

#### Scenario: User declines
- **WHEN** the user declines a proposed rule change
- **THEN** the rule file stays unchanged

### Requirement: Measure again and record
After a change the skill SHALL measure again, show the view before and after, stop after three rounds without gate 1
and let the user decide, and SHALL append one line per round to `evaluation/results/<rule-id>/improvements.md`.

#### Scenario: Earlier attempts
- **WHEN** `improvements.md` lists an attempt
- **THEN** the skill does not propose the same change again

### Requirement: Usage statistics
When usage statistics of the rule exist, the skill SHALL show them and name a rule that never finds anything, or
only false positives, as a candidate to retire.

#### Scenario: No data
- **WHEN** `yade stats show` has no row for the rule
- **THEN** the skill skips the step in one sentence
