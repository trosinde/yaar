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
- **THEN** it is counted as "unchecked", not as an error and not as a hit

#### Scenario: Sample of unchecked findings
- **WHEN** the run is scored
- **THEN** 20 unchecked findings are written for a trusted person to mark as justified, wrong or does not matter, and the report gives the shares

#### Scenario: One evidence or several
- **WHEN** the report gives hits and the marked sample
- **THEN** it gives them also for findings that rest on an entry with one evidence and with several, in the component of the evidence and outside it

#### Scenario: Two entries contradict each other
- **WHEN** two entries marked as contradicting both fit a place
- **THEN** the finding offers both ways as alternatives with their evidence and asks for nothing

### Requirement: Only what a trusted person wrote is evidence
The spike SHALL take knowledge only from threads opened by the chosen reviewers whose comment led to the rework asked for. A thread of YAAR and a
rework that followed a comment of YAAR SHALL NOT become or confirm an entry.

#### Scenario: Comment of YAAR
- **WHEN** a completed pull request holds a thread posted by YAAR and the code was changed after it
- **THEN** no entry is written or confirmed from it

#### Scenario: Entered as reviewer only, first step
- **WHEN** a chosen person is a reviewer of a pull request but opened no thread
- **THEN** the pull request gives no knowledge

### Requirement: Rework without a comment is captured on top, not instead

The spike SHALL be able to add knowledge from what was changed between the state the reviewers saw and the merge, in pull requests a chosen
reviewer commented or voted on, also where no comment stands. It SHALL NOT read again what the capture from comments read, SHALL NOT change or
repeat its results, and SHALL keep both apart: every number SHALL be available without the knowledge from rework. Changes the target branch
brought and rework near a comment of YAAR SHALL NOT count.

#### Scenario: Rework after a talk

- **WHEN** a chosen reviewer approved a pull request without a thread, and the developer changed the approach between its first state and the merge
- **THEN** the step "rework" offers that change to the model, and an entry from it says that it was seen in rework and nobody commented

#### Scenario: Rework at a captured comment

- **WHEN** a piece of rework lies at a thread the first capture read
- **THEN** it is marked covered and no model reads it again

#### Scenario: First run stays

- **WHEN** the rework was captured and replayed in a folder that holds a first run
- **THEN** hits and cost of the runs "none", "all" and "before" on the comments are what they were, and none of those runs was called again

#### Scenario: Target branch merged in between

- **WHEN** the target branch was merged into the pull request after the reviewers saw it
- **THEN** what that merge brought is no rework

### Requirement: The owner sees the findings like in a code review

The spike SHALL write, for every replayed pull request, a page that shows the changed code with the findings of a run at their lines, and
one overview page with the numbers of all runs. Every finding SHALL show the entry it comes from, the pull requests its evidence comes from,
the number of evidences, and whether it is a hit, partly a hit or unchecked. Beside it the page SHALL show how the people decided: the comment and what
was changed afterwards. The spike SHALL NOT print a probability.

#### Scenario: Finding from another pull request

- **WHEN** a finding in pull request 12 rests on an entry whose only evidence is pull request 7
- **THEN** the review view of pull request 12 shows the finding at its line with the entry, "generalised from pull request 7" and "one evidence"

#### Scenario: Pages stay local

- **WHEN** the report is written for a real project
- **THEN** overview, review views and `results.json` are in the local folder only and load nothing from the network

### Requirement: The replay can take every pull request

The spike SHALL be able to replay, in one run, every completed pull request of a period: those with a decision of the chosen reviewers, where
the review is compared with that decision, and those without, where only the findings are shown. Findings of the second kind SHALL count as
unchecked and SHALL NOT change the numbers of hits.

#### Scenario: Pull request no chosen reviewer saw

- **WHEN** the replay runs with all pull requests and one of them has no comment of a chosen reviewer
- **THEN** it is reviewed without knowledge and with the knowledge from before, and the overview lists it under "output only"

### Requirement: A large pull request is measured too

The spike SHALL NOT leave out a pull request because its change is too large for one call. It SHALL review every pull request the same way: the
parts of the change in which key words of an entry occur, with the heads of the entries that pointed at them, the full entry read on demand; and
without knowledge the same parts.

#### Scenario: Change above the limit

- **WHEN** the change of a pull request is above the limit and a term of an entry occurs in one of its hunks
- **THEN** that hunk is reviewed with the head of this entry, and the pull request is not counted as skipped

#### Scenario: Entry that never comes up

- **WHEN** an entry is not hit at the places it was learned from
- **THEN** the overview shows it with "0 of" its own places

### Requirement: The report tells what the review could not see
The report SHALL count, per run, how many target places stood in a part of the change the review got to see, and SHALL count the comments of
one pull request that gave the same entry as one decision, beside the count per place. Both SHALL come from stored data without a model call.

#### Scenario: A place outside the parts shown
- **WHEN** a target place stands in a hunk no key word pointed at
- **THEN** the page of the pull request says "not shown to the review" for it, and the report does not count it as shown

#### Scenario: Ten comments, one decision
- **WHEN** several comments of one pull request gave the same entry and a finding meets one of them
- **THEN** the report counts one decision and one decision hit, beside the places and hits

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
- **THEN** `report-public.md` holds numbers only, and the pages with examples stay in the local folder

#### Scenario: Names
- **WHEN** threads of the chosen reviewers are collected
- **THEN** no file of the spike holds the name or identity of who wrote a comment
