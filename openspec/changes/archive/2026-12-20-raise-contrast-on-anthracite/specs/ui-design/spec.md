## ADDED Requirements

### Requirement: Readable on every surface
Every text colour SHALL have at least 4.5 : 1 on every surface, also under the mouse and on the selected row; severity marks and the
frames of buttons and inputs SHALL have at least 3 : 1. The tests SHALL calculate it from `tokens.json` and SHALL fail for a text colour
that is not measured on a surface. Syntax colours of code SHALL have at least 4.5 : 1 on the marked line.

#### Scenario: New text colour
- **WHEN** a pull request adds a text colour without its pairs
- **THEN** the test names the missing pairs

#### Scenario: Dark blue keyword on the marked line
- **WHEN** a finding marks a line with a keyword that the highlighting paints dark blue
- **THEN** the keyword is a light blue with at least 4.5 : 1 on the red ground
