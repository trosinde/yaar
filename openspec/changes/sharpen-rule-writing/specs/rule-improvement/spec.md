## ADDED Requirements

### Requirement: Improve what the model sees
"Improve" SHALL ask whether the model that checks the rule sees what it needs before it changes the wording, and SHALL be able to
propose lines for `Context` and a new `applies_to`. It SHALL never remove lines of `Context`.

#### Scenario: Missing file
- **WHEN** the model reads that the rule needs a list it never gets
- **THEN** the proposal says "Step 2 · the model does not see what it needs" and shows the added `Context` and the instruction to
  read the file as a diff
