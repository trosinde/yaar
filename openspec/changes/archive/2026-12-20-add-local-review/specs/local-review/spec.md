## ADDED Requirements

### Requirement: Projects
The user SHALL be able to save projects (name, repository, rule folder) locally and use `--project <name>` instead of
the rule folder and the repository URL.

#### Scenario: Project shortcut
- **WHEN** `yaar gym measure DEMO-001 --project demo` runs and project `demo` has the rule folder `C:/rules/demo`
- **THEN** it runs as `yaar gym measure C:/rules/demo DEMO-001`

#### Scenario: Rule overview
- **WHEN** `yaar rules list` runs on the demo rules
- **THEN** each rule shows status, level, severity, bad and good cases, last measurement and the next step

### Requirement: Open pull requests
`yaar review prs` SHALL list the active pull requests with number, title, author, branches and date.

#### Scenario: List
- **WHEN** the repository has one active pull request 42
- **THEN** one line `#42  <title>  <author>  <source> -> <target>  <yyyy-MM-dd>` is printed

### Requirement: Review a pull request
`yaar review run` SHALL check the change of the pull request against the selected rules, one call per rule with the
gym's prompt, and print numbered findings.

#### Scenario: Single rule
- **WHEN** `--rule DEMO-001` is given and the change swallows an exception
- **THEN** finding `[1] [major | L2] DEMO-001 src/Demo/OrderWorker.cs:11 …` is printed and saved

#### Scenario: Active rules
- **WHEN** no rule is named
- **THEN** all enabled rules with status observe or released run

#### Scenario: No matching files
- **WHEN** a rule's `applies_to` matches no changed file
- **THEN** the rule is listed as skipped and not called

### Requirement: Apply findings
`yaar review apply` SHALL post only the chosen findings as comments under the user's account and SHALL refuse when the
pull request changed since the review.

#### Scenario: Post one finding
- **WHEN** `--finding 1` is given
- **THEN** one comment thread is posted on the finding's file and line

#### Scenario: Pull request changed
- **WHEN** the source commit differs from the reviewed one
- **THEN** nothing is posted and the error says to review again

### Requirement: False positive
`yaar review false-positive` SHALL add the finding's location as a good pull request case of the rule.

#### Scenario: New good case
- **WHEN** finding 1 is marked as false positive
- **THEN** `evaluation/expected-findings.md` has a new `expect: clean` case with repo, ref, base, head and file
