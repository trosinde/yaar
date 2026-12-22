## ADDED Requirements

### Requirement: Group in the finding queue
The finding queue SHALL show a group as one entry with the number of its places, and in the finding its cause, "Also at" with every place and "Also violates"
with every other rule. Every place SHALL show its rule and message, and "Decide alone" SHALL make it an entry of its own with its code; with a different decision it SHALL stay out of
the group. Numbers of what
waits for a decision SHALL count groups.

#### Scenario: Group of five
- **WHEN** a pull request has one group of five places and two single findings
- **THEN** the queue shows three entries, and To do says "Go through 3 findings"

#### Scenario: One place is different
- **WHEN** the user opens the third place of a group and marks it as wrong
- **THEN** that place is decided alone, and the group has four places
