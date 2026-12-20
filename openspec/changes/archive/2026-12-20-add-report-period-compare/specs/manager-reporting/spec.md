## ADDED Requirements

### Requirement: Compare periods
With "Compare periods" the quality report SHALL read the period of the same length before from the saved reviews only, show the
change of the share of pull requests with critical or major in points, the trend per rule and the commits of the rule repository
that changed a rule in the period.

#### Scenario: Quality got better
- **WHEN** 30 % of the reviewed pull requests had critical or major findings before and 10 % in the period, and DEMO-001 found something in 3 of 10 applicable pull requests before and in 1 of 10 now
- **THEN** the card says "▼ 20 pts against <period before>" and the column Trend shows "▼ 30 → 10 %" for DEMO-001

#### Scenario: Nothing reviewed before
- **WHEN** no pull request of the period before has a saved review
- **THEN** the card says "no reviewed PR in <period before>", the rules show "new", and nothing is reviewed

#### Scenario: Rule changed in the period
- **WHEN** a commit of 2026-12-03 "Narrow applies_to of DEMO-001" changed `rules/code/no-silent-catch.md`
- **THEN** "Rule changes in the period" lists "2026-12-03 · DEMO-001 · Narrow applies_to of DEMO-001"
