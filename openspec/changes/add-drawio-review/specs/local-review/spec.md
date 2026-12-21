## ADDED Requirements

### Requirement: Diagrams in PNG files
For a changed PNG that carries a draw.io diagram a review SHALL give the model the change of the diagram as text: shapes with the shape
they stand in, and connections with direction and label. Positions, sizes and colours SHALL NOT count. The read tool SHALL give the
same text for the file. No picture recognition SHALL be used.

#### Scenario: New connection
- **WHEN** a pull request adds a connection from "Order Worker" to "Billing Database" to the diagram of `docs/context.png`
- **THEN** the diff for a rule that applies to the file has the line "+  connection [Order Worker] -> [Billing Database]"

#### Scenario: Box moved
- **WHEN** only the position of a box changed
- **THEN** the diff has no line of the diagram

#### Scenario: Picture without a diagram
- **WHEN** the model reads a PNG without a draw.io diagram
- **THEN** it gets "picture without a draw.io diagram; its content cannot be read"

#### Scenario: Damaged diagram
- **WHEN** the diagram in the PNG cannot be read
- **THEN** the diff says "picture with a draw.io diagram that cannot be read", and the review goes on

### Requirement: Finding in a diagram
A finding in a PNG SHALL quote the shape or connection and SHALL have no line number; its comment SHALL stand on the file.

#### Scenario: Post
- **WHEN** a finding on the connection in `docs/context.png` is posted
- **THEN** the comment stands on the file `docs/context.png` without a line and quotes the connection
