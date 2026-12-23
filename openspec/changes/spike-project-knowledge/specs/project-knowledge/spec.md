# Spec Delta

## Purpose

Project knowledge is the implicit knowledge of trusted reviewers, captured from completed pull requests and applied in reviews without rules.
This spec states when it may be built and what the spike that proves it must respect.

## ADDED Requirements

### Requirement: Project knowledge is proven before it is built
Product code that captures project knowledge or reviews with it SHALL only be written after `docs/spikes/project-knowledge.md` answers all its
questions and the owner has confirmed the decision. The spike SHALL NOT change manager, command line, YAAR Web, rules or the rule repository,
and SHALL NOT post anything to a pull request.

#### Scenario: An answer is missing
- **WHEN** a question of the report is still marked "open"
- **THEN** no change that builds project knowledge into YAAR is proposed

#### Scenario: No-go
- **WHEN** the report ends with no-go
- **THEN** reviews stay as they are and the spike program is deleted

### Requirement: The spike measures with and without knowledge
The spike SHALL review every pull request of the measurement once without knowledge and once with it, with the same model and prompt, and SHALL
count a hit when the review remarks the same concern at a place where a trusted reviewer's comment led to the rework asked for. It SHALL give
the numbers for the same pull requests with all knowledge, for the same pull requests with the knowledge as it stood before each of them, and for
pull requests of another period.

#### Scenario: Knowledge from a later pull request
- **WHEN** the run "before" reviews a pull request closed on 3 November
- **THEN** no entry whose first evidence is from 3 November or later is offered to the model

#### Scenario: Same thing in other words
- **WHEN** the reviewer wrote "take this from the configuration" and the review says "read the capability from the device features, not from the type"
- **THEN** it counts as a hit

#### Scenario: Remark where nobody commented
- **WHEN** the review reports something at a place without a comment of a trusted reviewer
- **THEN** it is counted as "other remarks", not as an error and not as a hit

### Requirement: The spike reports the cost of both steps
The spike SHALL record input tokens, output tokens and cost of every model call and SHALL report them for capture and for replay per pull request,
as average and as sum, together with the cost per new entry and the cost per extra hit. A call of a model without a price SHALL be shown as
"no price", never as 0. The cost of measuring (judging hits) SHALL be shown apart from the cost that operation would have.

#### Scenario: Trial first
- **WHEN** the owner runs `capture` without `--all`
- **THEN** 10 pull requests are captured, and the program prints their cost and an estimate for the rest

#### Scenario: Interrupted run
- **WHEN** `replay` is started again after it was stopped at pull request 30 of 80
- **THEN** the first 30 are not reviewed again and cost nothing

### Requirement: Data of real pull requests stays on the computer
The spike SHALL write everything it reads or derives to a local folder of the user only. What goes into this repository SHALL contain counts,
tokens, cost and model ids only – no entry of the knowledge, comment, code, path, pull request number, title or name of a person.

#### Scenario: Report for the repository
- **WHEN** the owner runs `report`
- **THEN** `report-public.md` holds numbers only, and `report-local.md` with examples stays in the local folder

#### Scenario: Names
- **WHEN** threads of the chosen reviewers are collected
- **THEN** no file of the spike holds the name or identity of who wrote a comment
