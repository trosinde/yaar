# manager-automation Specification

## Purpose

Automation of the manager: scheduled runs, polling of new pull requests, posting per author and notifications (decision 54). Introduced by `add-manager-automation`.

## Requirements

### Requirement: Posting per author
The manager SHALL keep, on the user's computer only, Allow, Ask or Block per pull request author and a default for
everyone else (Ask), and show when a comment last went out for each author. Findings of observe rules SHALL always
be Ask.

#### Scenario: Default
- **WHEN** an author is not in the list
- **THEN** their findings wait in the queue (Ask)

### Requirement: Automatic run
An automatic run SHALL review the open pull requests of each project, skip unchanged ones when set, start no further
pull request once the budget is used, post released findings of Allow authors (refused when the pull request
changed), record released findings of Block authors as skipped, and leave every other finding in the queue.

#### Scenario: Allow and observe
- **WHEN** the author of pull request 42 is set to Allow and the run finds a released and an observe finding
- **THEN** the released finding is posted and recorded as posted, the observe finding waits in the queue

#### Scenario: Budget used
- **WHEN** the budget is used after the first of two pull requests
- **THEN** the second is left for the next run and the result says so

### Requirement: Scheduled run
The manager SHALL register the scheduled run in the Windows task scheduler on weekdays at the given times, also when
the manager is closed, and remove it when switched off. A running manager SHALL take over a scheduled start.

#### Scenario: Two times
- **WHEN** the user saves the times 07:10 and 13:10
- **THEN** two tasks run `YadeManager.exe --run-scheduled` Monday to Friday at those times

### Requirement: Polling and statistics
While the manager runs it SHALL start the automatic run every n minutes when polling is on, and collect the usage
statistics once a day after the given time.

#### Scenario: Interval passed
- **WHEN** polling is set to 15 minutes and 15 minutes passed since the last run
- **THEN** an automatic run starts

### Requirement: Pause automation
"Pause automation" in the tray menu and in the settings SHALL stop scheduled runs, polling and statistics until
"Resume automation"; the tray SHALL show the state Stopped meanwhile.

#### Scenario: Scheduled start while paused
- **WHEN** a scheduled start arrives while automation is paused
- **THEN** nothing runs and the log says why

### Requirement: Notifications
After an automatic run the manager SHALL show a notification when it found new critical or major findings (on by
default) and, when switched on, when findings wait for a decision; a click SHALL open the finding queue.

#### Scenario: New critical finding
- **WHEN** a run finds a new critical finding
- **THEN** a notification names the number of new critical and major findings

### Requirement: Automation without model access
Scheduled runs and polling SHALL start no review without model access and SHALL log the reason once per run. Their settings SHALL be
kept, and collecting the usage statistics SHALL go on.

#### Scenario: Scheduled time without access
- **WHEN** a scheduled time is reached without model access
- **THEN** no review starts, no error notification appears and the log says "no model access"
