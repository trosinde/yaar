# manager-settings Specification

## Purpose

Every setting of a project and of the manager is edited in the manager, nothing only in files (decision 62). Introduced by `complete-settings`.

## Requirements

### Requirement: Every project setting in the project settings
The project settings SHALL show and save every key of `yaar.json` that YAAR reads, SHALL keep keys they do not show,
and SHALL refuse a value the reader rejects without changing the file.

#### Scenario: Gym models
- **WHEN** the user ticks two models under "Gym models" and saves
- **THEN** `yaar.json` lists them under `gym.models`, is committed, and the gym uses them

#### Scenario: Wrong page address
- **WHEN** the wiki page address has no `{id}`
- **THEN** nothing is saved and the message names the problem

### Requirement: Wiki link after publishing
"Update wiki" SHALL set the link template also when the code wiki publishes a parent folder, and findings saved before
the link existed SHALL carry it when they are shown and posted.

#### Scenario: Whole repository as wiki
- **WHEN** the code wiki of the rule repository is mapped to `/` and the pages are in `wiki/`
- **THEN** the link template is `<wiki>?pagePath=/wiki/{category}/{id}`
