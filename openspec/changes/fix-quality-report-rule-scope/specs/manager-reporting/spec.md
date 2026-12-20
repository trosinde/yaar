## MODIFIED Requirements

### Requirement: Quality report
The quality report SHALL list the pull requests of a period, review those not yet covered by the rules in scope after
a question with an estimate, and show for the findings of the rules in scope: share with critical or major, findings
per pull request, cost, pull requests per month by worst finding, findings by level, hotspots by path, a table by rule
and the most notable pull requests; it SHALL export as Markdown.

#### Scenario: Second run
- **WHEN** the report was reviewed and nothing changed
- **THEN** no pull request is new and nothing is reviewed again

#### Scenario: Colours of the worst finding
- **WHEN** the months chart is shown
- **THEN** critical is red, major yellow, minor grey and clean green, and the green is not the accent colour

#### Scenario: Empty section says why
- **WHEN** the rules in scope found nothing in the period
- **THEN** "By rule" lists the rules with 0, and "Hotspots by path" and "Most notable pull requests" say
  `No finding of the rules in scope in this period`

## ADDED Requirements

### Requirement: Quality report coverage
A pull request SHALL count as reviewed only when its saved review at the current commit ran every enabled rule of the
scope. Saved reviews of the review run SHALL be reused; a pull request not covered SHALL be reviewed with the rules of
the scope, its saved review replaced whole. Header and tiles SHALL use this one count.

#### Scenario: Saved review of the review run is reused
- **WHEN** the review run checked open pull request 41 at its current commit with all observe and released rules and
  the report is opened with "released and observe"
- **THEN** pull request 41 counts as reviewed and no model is called for it

#### Scenario: Pull request without the observe rules is reviewed again
- **WHEN** completed pull request 40 was reviewed with the released rules only and the scope is "released and observe"
- **THEN** pull request 40 is new in the question, and after Yes it is reviewed with the observe and released rules

#### Scenario: Same count in header and tile
- **WHEN** 52 pull requests have a covering review at their current commit and 1 has a review at an older commit only
- **THEN** the header says `52 reviewed` and `1 reviewed at an older commit`, and the tile says `of 52 reviewed`


### Requirement: Quality report rule scope
The quality report SHALL offer the scope "Rules: released" and "Rules: released and observe" in its filter row, and
`yade report quality` the option `--with-observe`. The default SHALL be released; when the project has no enabled
released rule, the default SHALL be released and observe with a notice. Observe findings SHALL be marked `observe`
wherever a rule or pull request is listed. A scope without enabled rules SHALL review nothing and show no number.

#### Scenario: Project with observe rules only
- **WHEN** every enabled rule of the project is `observe` and the quality report opens
- **THEN** the scope is "released and observe", the report shows the observe findings and says
  `No released rule yet – showing observe rules. Observe findings are not posted.`

#### Scenario: Released only without released rules
- **WHEN** the project has no released rule and the owner chooses "Rules: released"
- **THEN** nothing is reviewed, no tile shows a number and the report says
  `No released rule in this project. Choose "released and observe" or release a rule.`

#### Scenario: Observe share
- **WHEN** the scope is "released and observe" and 30 of 120 findings come from observe rules
- **THEN** the findings tile says `30 of 120 from observe rules` and those rules carry `observe` in "By rule"

#### Scenario: Command line
- **WHEN** `yade report quality --with-observe` runs on a project with observe rules
- **THEN** the Markdown counts the observe findings and names the scope `released and observe` in its title line
