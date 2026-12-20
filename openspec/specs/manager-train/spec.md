# manager-train Specification

## Purpose

The Train area of the manager: rules, rule detail, gym, release and improving a rule in OpenCode (decisions 51, 52). Introduced by `add-manager-train`.

## Requirements

### Requirement: Rules page
"Rules" SHALL list the rules of the current project with the columns of `yaar rules list` (number, id, category,
title, status, level, severity, cases bad / good, measured, next) and filters "All", "In review", "Next step open",
category, status and level. Each row SHALL have at most one next-step button: "Add cases", "Measure", "Improve",
"Release" or none. A click on the row SHALL open the rule detail.

#### Scenario: Next step of a draft without a passing model
- **WHEN** a draft rule was measured and no model passed gate 1
- **THEN** its row shows "Improve"

#### Scenario: Filter next step open
- **WHEN** the user chooses "Next step open"
- **THEN** only rows with a next-step button are listed

### Requirement: Rule folder state and actions
The Rules page SHALL show the rule folder's branch, commit, local commits not pushed, server commits not pulled and
the number of errors, and offer "Sync rules", "Validate", "Generate examples and wiki" and "Measure untested (<n>)".

#### Scenario: Server has new commits
- **WHEN** the rule branch on the server is two commits ahead
- **THEN** the page shows "2 new commits on the server" next to "Sync rules"

### Requirement: Rule detail
The rule detail SHALL show id, title, category, level, severity, model and the status ladder draft → observe →
released → deprecated, and the tabs "Overview", "Rule text", "Test cases", "Measurements", "Examples and wiki" and
"History". It SHALL offer "Measure", the release of the next status and, for a released rule, "Demote to observe".
"Try on a pull request" SHALL say that it comes with the review phase.

#### Scenario: Measurements tab
- **WHEN** the rule has been measured twice
- **THEN** "Measurements" lists both, newest first, and shows the newest as a table with boxes per case and model

### Requirement: Release from the manager
"Release" SHALL show a level and severity proposal with its reason and similar rules, let the user change both, and
release with the same checks as `yaar gym release` (gate 1, gate 2, examples for `released`) as a local commit. With
"Push the rule repository afterwards" the rule branch SHALL be pushed; a push that is no fast-forward SHALL fail with
its reason and push nothing.

#### Scenario: Release refused
- **WHEN** a rule without a synthetic good case is released as `released`
- **THEN** the release is refused with the message of `yaar gym release` and the rule file is unchanged

#### Scenario: Demote
- **WHEN** the user demotes a released rule
- **THEN** its status becomes `observe` in a commit, without a measurement

### Requirement: Gym page
"Gym" SHALL list the measurements running and those of the last day, and show one measurement live: per model and
case one box per run (■ did what it should, □ not, × not run), progress and remaining time, and "Stop". A finished
measurement SHALL end in one of three ways with its next step: passed → "Release as observe", no model passed →
"Improve in OpenCode", incomplete → "Measure again".

#### Scenario: Live boxes
- **WHEN** a run of model-b on the case "bad: swallowed" finishes with a finding
- **THEN** the box of that run turns filled in the table without reloading

#### Scenario: Stop
- **WHEN** the user clicks "Stop"
- **THEN** the measurement ends, no result file is written and the list shows it as failed

### Requirement: Measure untested
"Measure untested" SHALL measure every rule that has cases and no measurement, after one confirmation naming the
rules and the most calls, one rule after the other, each with the result of the gym page.

#### Scenario: Confirmation
- **WHEN** three rules are untested with 30, 20 and 10 calls at most
- **THEN** the question reads "Measure 3 rules (DEMO-001, DEMO-005, DEMO-006) with up to 60 model calls?"

### Requirement: Improve and add cases in OpenCode
"Improve in OpenCode" and "Add cases" SHALL open OpenCode in the project's rule folder (OpenCode Desktop by its
project link, else `opencode <folder>` in a console) and copy the prompt for the skill to the clipboard, and say
both. Without OpenCode they SHALL show the download hint of "Settings › Assistant".

#### Scenario: Improve with OpenCode Desktop
- **WHEN** OpenCode Desktop is installed and the user clicks "Improve in OpenCode" for DEMO-005
- **THEN** OpenCode opens the rule folder and the clipboard holds "Use the skill yaar-gym-improve for rule DEMO-005 in
  project demo."

### Requirement: Training work is logged and survives the window
Every measurement, release, push, sync and OpenCode start SHALL go to the diagnostic log with its result. Closing the
window SHALL not stop a measurement; "Exit" SHALL ask "<n> jobs are running. Exit anyway?" while jobs run.

#### Scenario: Exit during a measurement
- **WHEN** a measurement runs and the user chooses "Exit" in the tray menu
- **THEN** the manager asks before it ends

### Requirement: Responsive window
Work that reads many files, calls git or a model, or runs longer than a moment SHALL run off the UI thread: jobs for
measurements, releases, syncs and model calls, background loads for pages (rules, rule detail, gym, search index,
branch check, OpenCode detection). While a page loads it SHALL show a wait indicator with what it does; while jobs
run a bar over every page SHALL show it; buttons of running actions SHALL be disabled. The window SHALL stay usable
throughout.

#### Scenario: Large rule folder
- **WHEN** the rules page reads a rule folder with many rules and measurements
- **THEN** the page shows "Reading rules …" with a wait indicator, and navigation and other pages keep working

#### Scenario: Measurement running
- **WHEN** a measurement runs and the user opens "Settings"
- **THEN** the settings open at once and the bar over the page shows that a job runs

### Requirement: Models on the gym page
The gym page and Settings › Models and prices SHALL show the gym models with their number and the default model, and SHALL let the user choose both there
from the models of the model sources, cheapest first. Saving SHALL write `gym.models` and `defaultModel` to `yaar.json` and
commit it.

#### Scenario: Choose three models
- **WHEN** the user clicks "Choose models", ticks three models and saves
- **THEN** the page says "Gym models (3): …" and the next measurement uses them

#### Scenario: In the settings
- **WHEN** the user opens Settings › Models and prices
- **THEN** the same card stands on top, without opening a project form

#### Scenario: Saved model not offered
- **WHEN** `yaar.json` names a model that no model source offers
- **THEN** it stays in the list, ticked, with "not offered by your model sources"

### Requirement: Gym models section
Settings › Gym models SHALL show the card of the gym page with the gym models and the default model, and below it the minimum
number of synthetic bad and good cases of a rule. Saving SHALL write `yaar.json` and commit it. This replaces the place Settings ›
Models and prices of the requirement "Models on the gym page".

#### Scenario: Minimum cases
- **WHEN** the user sets 3 bad cases and saves
- **THEN** `gym.minBadCases` is 3 and the gym models are unchanged

### Requirement: Filters show their value
The filters in the header of the rules table SHALL always show what is chosen, "All" at first, and SHALL keep it over a refresh.

#### Scenario: Open the rules
- **WHEN** the page Rules has loaded
- **THEN** Category, Status and Level show "All"

#### Scenario: Refresh with a filter
- **WHEN** Status is "released" and the page loads again
- **THEN** Status still shows "released" and only released rules are listed

### Requirement: States of a gym run
The gym page SHALL show for every run whether it did what it should, ran but did not, was skipped, did not reach the model, or still waits. Each state SHALL have a shape of its own, not only a colour, and SHALL be explained in the legend.

#### Scenario: A case is missed
- **WHEN** a model runs a bad case five times and finds nothing
- **THEN** the five boxes have a red outline and "0 of 5" stands below them

#### Scenario: Cases after a failed gate
- **WHEN** the model then stops early because gate 1 can no longer be passed
- **THEN** the boxes of its remaining cases are dashed, with "skipped, gate 1 failed" below them

### Requirement: Training needs model access
Without model access the manager SHALL NOT show "Measure", "Measure untested", "Measure again", "Improve in OpenCode", "Add cases",
"Propose level and severity" and the page "New rules". Rules, rule details, examples, wiki and stored measurements SHALL stay
usable. A next step that is not shown SHALL NOT count as waiting.

#### Scenario: Rules page
- **WHEN** the rules page opens without model access
- **THEN** it lists all rules with their stored results and shows no training button

#### Scenario: Release from a stored measurement
- **WHEN** a rule has a passed measurement in the rule repository
- **THEN** it can be released; level and severity are chosen by hand

#### Scenario: Numbers
- **WHEN** three rules wait for "Measure" and one waits for "Release"
- **THEN** "Train" shows 1

### Requirement: Readiness for released where rules are released
To do, Rules, Gym and the rule detail SHALL show which observe rules are "ready for released", with the thresholds of `yaar.json` and the
same numbers as the release question. To do and the rule detail SHALL also say what is missing. Pages SHALL be usable before the readiness
is read; when it cannot be read, only the hint is missing. It SHALL stay a hint: releasing a rule that is not ready stays possible.

#### Scenario: Rule is ready
- **WHEN** an observe rule was checked on 12 pull requests with a precision of 92 % and the thresholds are 10 and 80 %
- **THEN** To do lists it on top of the block Train with "ready for released", and Rules, Gym and the rule detail show "ready for released"

#### Scenario: Rule is not ready
- **WHEN** an observe rule was checked on 4 pull requests and nobody decided a finding
- **THEN** To do and the rule detail say that 10 pull requests are needed and that there is no decision yet

#### Scenario: Reviews not readable
- **WHEN** the saved reviews cannot be read
- **THEN** To do shows "observe · release when it held up", and the other pages show no hint
