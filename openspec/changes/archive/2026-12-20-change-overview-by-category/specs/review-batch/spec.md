## ADDED Requirements

### Requirement: One table per rule category
`yade review overview` SHALL print one table per rule category, sorted by category name, with only the rules, findings
and cost of that category. Rules that are no longer in the rule repository SHALL be shown in a last category `other`.

#### Scenario: Two categories
- **WHEN** the saved reviews hold findings of rules of the categories `code` and `resources`
- **THEN** the overview prints a table titled `code` and a table titled `resources`

#### Scenario: Category without a hit
- **WHEN** no rule of a category found anything
- **THEN** the default overview prints no table for it and names its rules under "Rules without a hit"

### Requirement: Table that fits a chat
Without `--all` a category with more than 8 rules with a hit SHALL be printed as one table of six columns that names
the critical and major rules per pull request with their number of findings and counts the minor ones.

#### Scenario: Nineteen rules
- **WHEN** 19 rules of a category have a hit
- **THEN** the overview prints one table with the columns light, PR, Title, Author, Findings and Rules, and one line with
  the hits per rule

#### Scenario: Only minor findings
- **WHEN** a pull request has only minor findings in that category
- **THEN** its minor rules are named

### Requirement: Overview page
`yade review overview` SHALL write the same overview as one HTML page without external resources next to the saved
reviews and print a link to it. Every text of a review SHALL be encoded.

#### Scenario: Link
- **WHEN** the overview is printed as Markdown
- **THEN** its last line is a link to the page

#### Scenario: Page cannot be written
- **WHEN** the file cannot be written
- **THEN** the tables are printed and a warning says why there is no page

#### Scenario: Open
- **WHEN** the user adds `--open`
- **THEN** the page opens in the default browser; without `--pr` the page of the last overview, without a new overview

### Requirement: Result comes from the command
The skill `yade-review-batch` SHALL show the output of `yade review overview` unchanged and SHALL NOT write a script,
collect output in files or build a table of its own.

#### Scenario: Many pull requests
- **WHEN** the batch covers 31 pull requests
- **THEN** the skill runs `yade review run` per pull request, then `yade review overview` once, and shows that output
