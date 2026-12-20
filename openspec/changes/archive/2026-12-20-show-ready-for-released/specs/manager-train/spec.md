## ADDED Requirements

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
