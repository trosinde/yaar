## ADDED Requirements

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
