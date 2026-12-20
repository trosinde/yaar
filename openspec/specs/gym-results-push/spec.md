# gym-results-push Specification

## Purpose

Gym results and releases reach the rule branch through a pull request that YAAR completes itself (decision 67). Introduced by `add-direct-push`.

## Requirements

### Requirement: Gym results reach the rule branch through a pull request
When a gym measurement ends, YAAR SHALL put its result files on a new branch `yaar-gym/<time>-<id>` based on the rule
branch, in a clone of its own, push it, open a pull request into the rule branch and set it to complete automatically
(squash, delete the source branch). It SHALL NOT commit, push or change anything in the user's rule folder, and SHALL
NOT bypass branch policies.

#### Scenario: Policies allow the pull request
- **WHEN** a measurement of one rule ends and the rule branch's policies need no reviewer
- **THEN** the pull request is completed, the result file is on the rule branch and the gym says
  `Result published to <rule branch> (pull request <id>)`

#### Scenario: A policy needs a reviewer
- **WHEN** the rule branch requires a reviewer
- **THEN** the pull request stays active with auto-complete on, the gym names the blocking policy, and the manager
  lists the pull request until it is completed or abandoned

#### Scenario: Unpushed rule edits stay local
- **WHEN** the user has an uncommitted rule edit and an unpushed commit in the rule folder and a measurement ends
- **THEN** the pull request contains only the result files; the rule folder still has the edit and the unpushed commit

#### Scenario: Batch measurement
- **WHEN** a batch measures five rules
- **THEN** one pull request holds the five result files

#### Scenario: No right to create a branch
- **WHEN** the push of the branch is refused
- **THEN** the gym names the missing right, the result stays in the rule folder, and the next measurement of that rule
  publishes every result file of the rule that is not on the rule branch yet

#### Scenario: Local only
- **WHEN** `yaar gym measure` runs with `--no-push`
- **THEN** no branch and no pull request are created

### Requirement: Releases go the same way
`yaar gym release` and "Release" in the manager SHALL publish the changed rule file and its newest result through a
pull request as above instead of a local commit; `--no-push` keeps today's local commit.

#### Scenario: Release
- **WHEN** a rule is released with model and level
- **THEN** a pull request with the rule file and the result is opened and set to complete automatically

### Requirement: Sync keeps working after a published result
"Sync rules" SHALL NOT stop because of an untracked result file under `evaluation/results/` whose path and content
arrive with the rule branch.

#### Scenario: Result came back through the rule branch
- **WHEN** the rule branch contains the result file that the gym wrote locally and the user syncs
- **THEN** the sync fast-forwards and the working copy has the file from the rule branch
