## ADDED Requirements

### Requirement: Export review results
YAAR SHALL export the saved reviews of a project, optionally of one code repository and reviewed since a date, with
their history into one file. It SHALL NOT export decisions, usage records, gym runs, logs, settings, keys or tokens.

#### Scenario: Export of a project
- **WHEN** the user exports the review results of a project with two reviewed pull requests
- **THEN** the file holds both latest reviews and their history entries, and no triage file content

#### Scenario: Warning
- **WHEN** the export dialog is open
- **THEN** it says that the file contains code quotes and must never go into the rule repository

### Requirement: Import with preview
Before writing YAAR SHALL show every pull request of the file as new, newer, same, older or not possible. New and newer
SHALL be ticked, same and older not. Nothing SHALL be removed and the import SHALL be written completely or not at all.

#### Scenario: Newer review
- **WHEN** the file has a review of another source commit saved later than the local one
- **THEN** it is shown as newer, ticked, and after the import it is the latest review of that pull request

#### Scenario: Older review
- **WHEN** the file has a review saved earlier than the local one and the user ticks it
- **THEN** it goes into the history only and the local latest review stays

#### Scenario: Error while writing
- **WHEN** writing one review fails
- **THEN** the saved reviews are as before the import

### Requirement: Review results in YAAR Web
YAAR Web SHALL let project admins of a project and server admins import a review results file of the manager into the
project with the same preview and checks, and export the project's review results in the same format. Reviewers SHALL
get neither.

#### Scenario: Manager to web
- **WHEN** a project admin uploads a file exported from the manager for the same code repository
- **THEN** the preview lists its pull requests, and after the import their findings show on Review and Findings

#### Scenario: Reviewer
- **WHEN** a reviewer of the project calls the upload or the download
- **THEN** the server answers 403

#### Scenario: Web to manager
- **WHEN** a manager imports a file exported from YAAR Web
- **THEN** the reviews are imported like those of another manager

### Requirement: Crafted files
YAAR SHALL import only reviews of code repositories of a project on this computer and SHALL derive every file name
itself.

#### Scenario: Unknown repository
- **WHEN** a review names a repository that no project here has
- **THEN** it is shown as not possible and nothing is written for it

#### Scenario: Path in the file
- **WHEN** a finding names a file `../../x` or a pull request number that is not positive
- **THEN** that review is shown as not possible

### Requirement: Imported reviews cost nothing here
An imported review SHALL count for findings, deciding, posting and the quality report, and SHALL keep the scheduled run
from reviewing the same source commit again. It SHALL never be written to the usage outbox nor counted in what this
computer spent today.

#### Scenario: Scheduled run
- **WHEN** an imported review has the current source commit of an open pull request
- **THEN** the scheduled run does not review that pull request

#### Scenario: Today
- **WHEN** a review is imported today
- **THEN** "Today" on To do shows no cost and no model call for it

#### Scenario: Own review afterwards
- **WHEN** the user reviews the same commit again
- **THEN** the own review replaces the imported one and is no longer marked imported
