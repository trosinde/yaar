# finding-code-reference Specification

## Purpose

A finding speaks about its place in the code: it quotes the line, says why it breaks the rule there and names a concrete change (decision 80). Introduced by `change-finding-code-reference`.

## Requirements

### Requirement: Finding speaks about its place
Each finding SHALL quote the line that breaks the rule, say why the code breaks the rule at this place and name a concrete change. The
prompt SHALL ask for this after the rule, without an edit of the rule.

#### Scenario: Comment
- **WHEN** a finding with a real line is posted
- **THEN** the comment holds the line in a code block, the reason, the change and the link to the rule

### Requirement: Check without a model
YAAR SHALL check each finding without a model: the quoted line stands in the file, message and fix are there, and one of them names
something of the code around the line. The line number SHALL follow the quoted line.

#### Scenario: Wrong line number
- **WHEN** the model quotes line 11 and says line 3
- **THEN** the finding is at line 11

#### Scenario: General text
- **WHEN** message and fix name nothing of the code around the line
- **THEN** the finding is incomplete

### Requirement: Exactly one correction
For incomplete findings YAAR SHALL ask the model exactly once more. The correction SHALL NOT change the number of findings or their file,
and a failed or useless correction SHALL keep the first answer. Tokens, cost and time SHALL hold both calls.

#### Scenario: Complete answer
- **WHEN** every finding is complete, or there is none
- **THEN** there is no second call

#### Scenario: Still no real line
- **WHEN** the second answer quotes no line of the file either
- **THEN** the finding is kept, and manager and command line say that the place needs a check

### Requirement: Measured with an older prompt
A gym result SHALL hold the version of the prompt. Rules whose last measurement has an older version SHALL be offered for measuring again
and SHALL keep their status.

#### Scenario: After the update
- **WHEN** a released rule with test cases was measured before this change
- **THEN** the rules page offers "Measure untested and outdated" with this rule, and reviews still run it
