# manager-ux Specification

## Purpose

Details of the first use of the manager that make it work without help, for example finding OpenCode Desktop without admin rights. Introduced by `polish-manager-first-use`.

## Requirements

### Requirement: OpenCode Desktop is found without admin rights
The manager SHALL find OpenCode Desktop by its registered `opencode://` link, by any installed program name that
contains "opencode", and by its program folder under `%LOCALAPPDATA%\Programs`, and SHALL say where it looked when
nothing is found.

#### Scenario: Installed per user
- **WHEN** OpenCode Desktop was installed without admin rights under another display name
- **THEN** the assistant says "OpenCode Desktop found"

### Requirement: Update wiki publishes the examples
"Update wiki" SHALL write the examples of every rule, write the wiki pages, commit the rule files whose examples
changed together with the wiki folder and `yade.json`, push the rule branch and name every rule without examples with
the reason.

#### Scenario: Rule without a good case
- **WHEN** a rule has a synthetic bad case with code but no good case
- **THEN** the message lists the rule with "no good case with code" and its page has no examples

### Requirement: A running review can be reached from every page
While a review runs, every other page SHALL show a bar that leads back to the run, and the job in the jobs list SHALL
link to it.

#### Scenario: Back to the run
- **WHEN** the user starts a review and opens the rules page
- **THEN** a bar "Review running · <step>" is shown and "Show" opens the run with its lines and progress

### Requirement: Running jobs stay visible
The jobs list SHALL show running jobs first, newest first, and SHALL scroll.

#### Scenario: Many finished jobs
- **WHEN** more jobs are finished than fit into the list and one job runs
- **THEN** the running job is the first line

### Requirement: Timing in the log
The manager SHALL write one log line (source "perf") per page load with background time, UI time and the number of
rows, one per navigation and one per drawing of a page with the number of table rows.

#### Scenario: Rules page with many rules
- **WHEN** the user opens the rules page
- **THEN** the log has a "perf" line with the read time, the apply time and "rows <n>"
