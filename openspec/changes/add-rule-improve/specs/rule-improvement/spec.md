## ADDED Requirements

### Requirement: Improve without OpenCode
YAAR SHALL propose an improvement of a rule with the project's model access in the manager, the command line and YAAR Web,
after showing the estimated cost: the step that applies (overlap, too narrow or too broad, the case), the change to the
rule text as a diff and a synthetic case. Nothing SHALL change before the person accepts.

#### Scenario: Too broad
- **WHEN** the model reads that the rule flags generated names in a good case
- **THEN** the proposal says "Step 2 · too broad", shows the new "Do not flag" as a diff and the rule file is unchanged

### Requirement: Accept and measure again
Accepting SHALL write the rule text and the case, record the round in `improvements.md` and measure the rule again; a
text that does not load SHALL be restored.

#### Scenario: Accepted
- **WHEN** the person accepts a proposal
- **THEN** the rule has the new section, the case is added, `improvements.md` has the round and the gym measures next

### Requirement: Three rounds
After three accepted rounds since the last measurement that passed gate 1, YAAR SHALL not ask the model again and SHALL
leave the decision to the person.

#### Scenario: Fourth round
- **WHEN** three rounds are recorded and the person clicks Improve
- **THEN** no model call is made and the person is told to decide
