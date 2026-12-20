## ADDED Requirements

### Requirement: Measure untested in the browser
Train SHALL offer admins of the project "Measure untested" when at least one rule's next step is "measure" or its last
measurement used an older prompt. The confirmation SHALL name the rules, the most model calls and the estimate, and SHALL say
how many rules were measured with an older prompt. "Start" SHALL queue one measurement per rule.

#### Scenario: Two untested rules
- **WHEN** a project admin clicks "Measure untested" with two draft rules that have test cases and no measurement
- **THEN** the page asks "Measure 2 rules (<id>, <id>) with up to <N> model calls?" with the estimate, and after "Start" Jobs
  lists two measurements

#### Scenario: Nothing to measure
- **WHEN** every rule is measured with the current prompt
- **THEN** "Measure untested" is not shown

### Requirement: Examples and wiki pages from the browser
Train SHALL offer admins "Write examples" and "Write wiki pages". Both SHALL change only the local rule folder; the changed
files SHALL appear under "Rule folder" and reach the rule repository only with "Commit and push". Rules without a synthetic
bad and good case SHALL be listed with the reason.

#### Scenario: Write examples
- **WHEN** an admin clicks "Write examples" in the demo project
- **THEN** the rules with both cases get `## Examples`, the page lists "<id> (no good case with code)" for a rule without a
  good case, and "Commit and push" is enabled

### Requirement: Report a missed problem in the browser
The findings of a review SHALL offer "Report a missed problem" to everybody who decides on findings of the project: rule of
the review, the file as a path in the repository and an optional line; a path with ".." or an absolute path SHALL be refused. It SHALL add a bad case of the pull request to the local rule
folder and say so.

#### Scenario: Reviewer reports a miss
- **WHEN** a reviewer reports a missed problem for DEMO-001 in a file of the demo pull request
- **THEN** the page says "Added as a case of DEMO-001: bad: missed in pull request <n> <file>" and the case is in the local
  rule folder

### Requirement: Ready for released in the browser
Train, the gym page and the block Train of To do SHALL mark an observe rule that meets the readiness of `yaar.json` with
"ready for released". Rule effectiveness SHALL offer admins of the project "Release as released" and "Back to gym" for such a
rule; "Back to gym" SHALL open the gym page of the rule with the measurement confirmation.

#### Scenario: Ready rule
- **WHEN** an observe rule has enough reviews and precision in the statistics of the demo project
- **THEN** Train shows "ready for released" below its status and "Release as released" on rule effectiveness releases it in the
  local rule folder

#### Scenario: Reviewer
- **WHEN** a reviewer opens rule effectiveness
- **THEN** "Release as released" and "Back to gym" are not shown
