# manager-tray Specification

## Purpose

The tray menu of the manager beyond the tray standard: the review lines of the concept, "Go through findings (N)" and "Run review now". Introduced by `polish-tray-menu`.

## Requirements

### Requirement: Review from the tray
The tray menu SHALL show "Go through findings (N)" with the findings of the current project waiting for a decision, which opens
the finding queue of their pull requests, and "Run review now", which starts the review of the open pull requests with the last
filters; "Run review now" SHALL be hidden without model access.

#### Scenario: Findings waiting
- **WHEN** pull request 42 has 2 findings without a decision
- **THEN** the tray menu shows "Go through findings (2)" and a click opens the queue at "1 of 2"

#### Scenario: Nothing waiting
- **WHEN** no finding waits
- **THEN** "Go through findings (0)" is disabled
